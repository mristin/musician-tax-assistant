using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Schema;

namespace MusicianTax.Constraints;

/// <summary>
/// Runs the checks on an extraction and chooses other readings where exactly one
/// combination satisfies every check (DESIGN.md §7.6.2). Never invents a value.
/// </summary>
public static class ConstraintChecker
{
    /// <summary>Readings per field taken into the search.</summary>
    public const int TopReadings = 3;

    /// <summary>Largest number of combinations searched.</summary>
    public const int MaxCombinations = 4096;

    private sealed record Option(
        JsonNode? Value,
        string Text,
        double Score,
        IReadOnlyList<EvidenceRef> Evidence,
        bool Current
    );

    public static ConstraintReport Check(DocumentExtraction extraction)
    {
        var fields = extraction.Fields;
        var baseValues = Checks.ValuesOf(fields);
        var before = Checks.Run(baseValues);
        var node = JsonSerializer.SerializeToNode(fields, Json.Compact)!.AsObject();
        var options = new SortedDictionary<string, List<Option>>(StringComparer.Ordinal);
        var ambiguous = new HashSet<string>(StringComparer.Ordinal);
        foreach (var f in Checks.MoneyFields.Concat(Checks.DateFields))
        {
            var o = node[f]!.AsObject();
            var state = (string)o["state"]!;
            var list = new List<Option>();
            if (state == FieldStates.Present)
            {
                list.Add(
                    new Option(
                        o["value"]!.DeepClone(),
                        (string?)o["visible_text"] ?? "",
                        extraction.Scores.GetValueOrDefault(f, 1.0),
                        o["evidence"].Deserialize<List<EvidenceRef>>(Json.Compact) ?? [],
                        true
                    )
                );
            }
            else
            {
                list.Add(new Option(null, "", 1.0, [], true));
                if (state == FieldStates.Ambiguous)
                {
                    ambiguous.Add(f);
                    foreach (var c in o["candidates"]!.AsArray())
                    {
                        list.Add(
                            new Option(
                                c!["value"]!.DeepClone(),
                                (string?)c["visible_text"] ?? "",
                                0.5,
                                c["evidence"].Deserialize<List<EvidenceRef>>(Json.Compact) ?? [],
                                false
                            )
                        );
                    }
                }
            }

            if (extraction.Alternatives.TryGetValue(f, out var alts))
            {
                foreach (var a in alts.Take(TopReadings))
                {
                    if (
                        !list.Any(x => x.Value is not null && JsonNode.DeepEquals(x.Value, a.Value))
                    )
                    {
                        list.Add(
                            new Option(
                                a.Value.DeepClone(),
                                a.VisibleText,
                                Math.Max(a.Score, 1e-6),
                                a.Evidence,
                                false
                            )
                        );
                    }
                    else if (
                        list.FirstOrDefault(x =>
                            !x.Current
                            && x.Value is not null
                            && JsonNode.DeepEquals(x.Value, a.Value)
                        ) is
                        { } same
                    )
                    {
                        list[list.IndexOf(same)] = same with { Score = Math.Max(a.Score, 1e-6) };
                    }
                }
            }

            if (list.Count > 1)
            {
                options[f] = list;
            }
        }

        var violatedBefore = before
            .Where(c => c.Status == CheckStatus.Violated)
            .Select(c => c.Name)
            .ToHashSet(StringComparer.Ordinal);
        var decisions = new List<ConstraintDecision>();
        var review = new List<string>();
        var after = before;
        if (options.Count > 0 && (violatedBefore.Count > 0 || ambiguous.Count > 0))
        {
            var keys = options.Keys.ToList();
            while (keys.Aggregate(1L, (p, k) => p * options[k].Count) > MaxCombinations)
            {
                var widest = keys.MaxBy(k => options[k].Count)!;
                options[widest] = options[widest]
                    .Take(Math.Max(2, options[widest].Count - 1))
                    .ToList();
            }

            var satisfying =
                new List<(int[] Choice, double Objective, List<CheckResult> Results)>();
            var choice = new int[keys.Count];
            while (true)
            {
                var values = With(baseValues, keys, choice, options);
                var results = Checks.Run(values);
                var checkableBefore = before
                    .Where(c => c.Status != CheckStatus.NotCheckable)
                    .Select(c => c.Name)
                    .ToHashSet(StringComparer.Ordinal);
                var ok =
                    results.All(r => r.Status != CheckStatus.Violated)
                    && results
                        .Where(r => checkableBefore.Contains(r.Name))
                        .All(r => r.Status == CheckStatus.Satisfied);
                if (ok)
                {
                    var objective = keys.Select((k, i) => Math.Log(options[k][choice[i]].Score))
                        .Sum();
                    satisfying.Add(((int[])choice.Clone(), objective, results));
                }

                var pos = 0;
                while (pos < keys.Count && ++choice[pos] == options[keys[pos]].Count)
                {
                    choice[pos] = 0;
                    pos++;
                }

                if (pos == keys.Count)
                {
                    break;
                }
            }

            // Distinct value combinations that satisfy every check.
            var distinct = satisfying
                .GroupBy(s =>
                    string.Join(
                        "|",
                        keys.Select((k, i) => options[k][s.Choice[i]].Value?.ToJsonString() ?? "∅")
                    )
                )
                .Select(g => g.MaxBy(s => s.Objective))
                .ToList();
            if (distinct.Count == 1)
            {
                var (best, _, results) = distinct[0];
                var fixedChecks = results
                    .Where(r =>
                        r.Status == CheckStatus.Satisfied && violatedBefore.Contains(r.Name)
                    )
                    .Select(r => r.Name)
                    .ToList();
                var resolves = keys.Where(
                        (k, i) => ambiguous.Contains(k) && options[k][best[i]].Value is not null
                    )
                    .Any();
                if (fixedChecks.Count > 0 || resolves)
                {
                    var deciding = results
                        .Where(r => r.Status == CheckStatus.Satisfied)
                        .Select(r => r.Name)
                        .ToList();
                    for (var i = 0; i < keys.Count; i++)
                    {
                        var opt = options[keys[i]][best[i]];
                        if (opt.Current)
                        {
                            continue;
                        }

                        var o = node[keys[i]]!.AsObject();
                        var from =
                            (string)o["state"]! == FieldStates.Present
                                ? o["value"]!.DeepClone()
                                : null;
                        node[keys[i]] = new JsonObject
                        {
                            ["state"] = FieldStates.Present,
                            ["value"] = opt.Value!.DeepClone(),
                            ["visible_text"] = opt.Text,
                            ["evidence"] = JsonSerializer.SerializeToNode(
                                opt.Evidence,
                                Json.Compact
                            ),
                        };
                        decisions.Add(
                            new ConstraintDecision(keys[i], from, opt.Value!.DeepClone(), deciding)
                        );
                    }

                    after = results;
                }
            }
            else if (distinct.Count > 1 && violatedBefore.Count > 0)
            {
                review.Add("constraints_undecided");
            }
        }

        var finalFields = node.Deserialize<DocumentFields>(Json.Compact)!;
        foreach (var c in after.Where(c => c.Status == CheckStatus.Violated))
        {
            review.Add($"conflict:{c.Name}");
        }

        return new ConstraintReport
        {
            SourceSha256 = extraction.SourceSha256,
            Checks = after,
            Decisions = decisions,
            Derivable = Derive(finalFields),
            Fields = finalFields,
            Review = review,
        };
    }

    private static CheckValues With(
        CheckValues baseValues,
        List<string> keys,
        int[] choice,
        SortedDictionary<string, List<Option>> options
    )
    {
        var money = new Dictionary<string, long?>(baseValues.Money, StringComparer.Ordinal);
        var dates = new Dictionary<string, DateOnly?>(baseValues.Dates, StringComparer.Ordinal);
        for (var i = 0; i < keys.Count; i++)
        {
            var v = options[keys[i]][choice[i]].Value;
            if (money.ContainsKey(keys[i]))
            {
                money[keys[i]] = v is JsonObject o ? (long?)o["minor"] : null;
            }
            else
            {
                dates[keys[i]] = v is null
                    ? null
                    : DateOnly.ParseExact((string)v!, "yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        return baseValues with
        {
            Money = money,
            Dates = dates,
        };
    }

    /// <summary>Values that follow from printed ones (DESIGN.md §7.6: listed, never filled in).</summary>
    public static List<Derivation> Derive(DocumentFields f)
    {
        var result = new List<Derivation>();
        Money? P(FieldValue<Money> v) => v is FieldValue<Money>.Present p ? p.Value : null;
        var net = P(f.NetTotal);
        var vat = P(f.VatTotal);
        var gross = P(f.GrossTotal);
        void Add(string field, Money m, string formula) =>
            result.Add(
                new Derivation(field, JsonSerializer.SerializeToNode(m, Json.Compact)!, formula)
            );
        if (net is null && vat is { } v1 && gross is { } g1 && v1.Currency == g1.Currency)
        {
            Add("net_total", g1 - v1, "gross_total - vat_total");
        }
        else if (vat is null && net is { } n2 && gross is { } g2 && n2.Currency == g2.Currency)
        {
            Add("vat_total", g2 - n2, "gross_total - net_total");
        }
        else if (gross is null && net is { } n3 && vat is { } v3 && n3.Currency == v3.Currency)
        {
            Add("gross_total", n3 + v3, "net_total + vat_total");
        }

        if (
            P(f.ClosingBalance) is null
            && P(f.OpeningBalance) is { } o
            && f.StatementLines.Count > 0
            && f.StatementLines.All(s =>
                s.Amount is FieldValue<Money>.Present p && p.Value.Currency == o.Currency
            )
        )
        {
            var sum = f.StatementLines.Aggregate(o, (acc, s) =>
                acc + ((FieldValue<Money>.Present)s.Amount).Value
            );
            Add("closing_balance", sum, "opening_balance + Σ statement_lines[].amount");
        }

        return result;
    }
}

using System.Globalization;
using System.Text;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Reconciliation;

/// <summary>An evidence document (invoice, receipt) as reconciliation sees it.</summary>
public sealed record Evidence(
    string Id,
    string? Number,
    DateOnly? Date,
    Money? Gross,
    string? IssuerName,
    string? RecipientName
)
{
    public static Evidence Of(string id, DocumentFields f) =>
        new(
            id,
            f.DocumentNumber is FieldValue<string>.Present n ? n.Value : null,
            f.DocumentDate is FieldValue<DateOnly>.Present d ? d.Value : null,
            GrossOf(f),
            f.IssuerName is FieldValue<string>.Present i ? i.Value : null,
            f.RecipientName is FieldValue<string>.Present r ? r.Value : null
        );

    /// <summary>
    /// The gross total; if it was not read, net plus VAT in one currency (what the tax draft
    /// counts too), so that a payment of the total can still be found.
    /// </summary>
    private static Money? GrossOf(DocumentFields f) =>
        f.GrossTotal is FieldValue<Money>.Present g ? g.Value
        : f.NetTotal is FieldValue<Money>.Present n
        && f.VatTotal is FieldValue<Money>.Present v
        && n.Value.Currency == v.Value.Currency
            ? new Money(
                n.Value.Minor + (Math.Sign(n.Value.Minor) * Math.Abs(v.Value.Minor)),
                n.Value.Currency
            )
        : null;
}

/// <summary>One line of a bank statement.</summary>
public sealed record StatementEntry(
    string Id,
    DateOnly? Date,
    Money? Amount,
    string? Counterparty,
    string? Reference
)
{
    public static IEnumerable<StatementEntry> Of(string documentId, DocumentFields f) =>
        f.StatementLines.Select(
            (s, i) =>
                new StatementEntry(
                    documentId + "#" + i.ToString(CultureInfo.InvariantCulture),
                    s.BookingDate is FieldValue<DateOnly>.Present d ? d.Value : null,
                    s.Amount is FieldValue<Money>.Present a ? a.Value : null,
                    s.Counterparty is FieldValue<string>.Present c ? c.Value : null,
                    s.Reference is FieldValue<string>.Present r ? r.Value : null
                )
        );
}

/// <summary>The three pair models of one reconciler (DESIGN.md §7.8).</summary>
public sealed record ReconcilerModel
{
    public string SchemaVersion { get; init; } = SchemaVersions.Reconciliation;

    public required string ModelVersion { get; init; }

    public required string Dataset { get; init; }

    /// <summary>Evidence ↔ evidence: same transaction.</summary>
    public required PairModel Evidence { get; init; }

    /// <summary>Statement line ↔ statement line: same payment.</summary>
    public required PairModel Lines { get; init; }

    /// <summary>Evidence ↔ statement line: the line pays the evidence.</summary>
    public required PairModel Payment { get; init; }
}

/// <summary>How a payment match was found.</summary>
public enum MatchKind
{
    /// <summary>One transaction, one payment (scored pair assignment).</summary>
    OneToOne,

    /// <summary>One transaction paid by several transfers whose amounts sum to its total.</summary>
    Partial,

    /// <summary>One transfer that pays several transactions whose totals sum to its amount.</summary>
    Combined,
}

/// <summary>A link between an evidence group and a line group.</summary>
public sealed record PaymentMatch(int EvidenceGroup, int LineGroup, double Score, MatchKind Kind);

/// <summary>The result for one archive (one world).</summary>
public sealed record Reconciliation(
    IReadOnlyList<IReadOnlyList<string>> EvidenceGroups,
    IReadOnlyList<IReadOnlyList<string>> LineGroups,
    IReadOnlyList<PaymentMatch> Matches
)
{
    /// <summary>The line groups that pay evidence group <paramref name="g"/>.</summary>
    public IEnumerable<int> LineGroupsOf(int g) =>
        Matches.Where(m => m.EvidenceGroup == g).Select(m => m.LineGroup);
}

/// <summary>Comparisons, blocking, grouping and assignment (DESIGN.md §7.8).</summary>
public static class Reconciler
{
    public static readonly IReadOnlyList<string> EvidenceComparisons =
    [
        "number",
        "amount",
        "date",
        "issuer",
    ];

    public static readonly IReadOnlyList<string> LineComparisons =
    [
        "amount",
        "date",
        "counterparty",
        "reference",
    ];

    public static readonly IReadOnlyList<string> PaymentComparisons =
    [
        "amount",
        "days",
        "name",
        "reference",
    ];

    /// <summary>Lines booked this many days before to after the document date are candidates.</summary>
    public const int MinDays = -30;

    public const int MaxDays = 180;

    internal static string Alnum(string? s)
    {
        if (s is null)
        {
            return "";
        }

        var sb = new StringBuilder();
        foreach (var c in TextNormalizer.Fold(s))
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    // Tokens with a digit are numbers, not name words: a document number read into the
    // counterparty column of an unseen layout must not make the names differ.
    private static HashSet<string> Tokens(string? s) =>
        s is null
            ? []
            :
            [
                .. TextNormalizer
                    .Fold(s)
                    .Split([' ', ',', '.', '-', '/', '&'], StringSplitOptions.RemoveEmptyEntries)
                    .Where(t => t.Length > 1 && !t.Any(char.IsDigit)),
            ];

    private static string NameLevel(string? a, string? b)
    {
        if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b))
        {
            return "na";
        }

        var (x, y) = (Tokens(a), Tokens(b));
        if (x.Count == 0 || y.Count == 0)
        {
            return "na";
        }

        var j = (double)x.Intersect(y).Count() / x.Union(y).Count();
        return j >= 0.5 ? "high"
            : j > 0 ? "some"
            : "none";
    }

    private static string AmountLevel(Money? a, Money? b)
    {
        if (a is not { } x || b is not { } y)
        {
            return "na";
        }

        if (x.Currency != y.Currency)
        {
            return "currency";
        }

        var (p, q) = (Math.Abs(x.Minor), Math.Abs(y.Minor));
        if (p == q)
        {
            return "equal";
        }

        return Math.Abs(p - q) <= Math.Max(p, q) / 100 ? "near" : "differ";
    }

    private static string DaysLevel(DateOnly? a, DateOnly? b)
    {
        if (a is not { } x || b is not { } y)
        {
            return "na";
        }

        var d = y.DayNumber - x.DayNumber;
        return d switch
        {
            < -7 => "before",
            < 0 => "week_before",
            0 => "same",
            <= 14 => "two_weeks",
            <= 45 => "six_weeks",
            <= 120 => "four_months",
            _ => "later",
        };
    }

    public static string[] CompareEvidence(Evidence a, Evidence b)
    {
        var (na, nb) = (Alnum(a.Number), Alnum(b.Number));
        return
        [
            na.Length == 0 || nb.Length == 0 ? "na"
            : na == nb ? "equal"
            : "differ",
            AmountLevel(a.Gross, b.Gross),
            a.Date is null || b.Date is null ? "na"
            : a.Date == b.Date ? "same"
            : Math.Abs(a.Date.Value.DayNumber - b.Date.Value.DayNumber) <= 31 ? "month"
            : "far",
            NameLevel(a.IssuerName, b.IssuerName),
        ];
    }

    public static string[] CompareLines(StatementEntry a, StatementEntry b) =>
        [
            a.Amount is { } x && b.Amount is { } y ? (SameAbs(x, y) ? "equal" : "differ") : "na",
            a.Date is null || b.Date is null ? "na"
            : a.Date == b.Date ? "same"
            : "differ",
            NameLevel(a.Counterparty, b.Counterparty),
            Alnum(a.Reference) is { Length: > 0 } ra && Alnum(b.Reference) is { Length: > 0 } rb
                ? (ra == rb ? "equal" : "differ")
                : "na",
        ];

    public static string[] ComparePayment(Evidence e, StatementEntry s)
    {
        var number = Alnum(e.Number);
        // Counterparty and reference together: an unseen layout may split the name and the
        // purpose across the two columns. A "reference" that only repeats words of the names
        // (a legal form, a surname) is such a split, and its lack of the number says nothing.
        var text = Alnum(s.Counterparty) + Alnum(s.Reference);
        var names = Tokens(e.IssuerName);
        names.UnionWith(Tokens(e.RecipientName));
        names.UnionWith(Tokens(s.Counterparty));
        var informative =
            Alnum(s.Reference).Any(char.IsDigit) || !Tokens(s.Reference).IsSubsetOf(names);
        var reference = informative ? text : "";
        if (number.Length >= 3 && text.Contains(number, StringComparison.Ordinal))
        {
            reference = text;
        }

        return
        [
            AmountLevel(e.Gross, s.Amount),
            DaysLevel(e.Date, s.Date),
            NameLevel(e.IssuerName, s.Counterparty) is var i && i == "high" ? i
            : NameLevel(e.RecipientName, s.Counterparty) is var r && r == "high" ? r
            : i == "some" || r == "some" ? "some"
            // One of the two names is the user's own, so "none" on one side says nothing
            // when the other side is unreadable: only two readable, unrelated names are "none".
            : i == "na" || r == "na" ? "na"
            : "none",
            number.Length < 3 || reference.Length == 0 ? "na"
            : reference.Contains(number, StringComparison.Ordinal) ? "contains"
            : "no",
        ];
    }

    /// <summary>Candidate evidence pairs: same amount, number or date (blocking).</summary>
    public static bool EvidenceCandidates(Evidence a, Evidence b) =>
        (a.Gross is { } x && b.Gross is { } y && Math.Abs(x.Minor) == Math.Abs(y.Minor))
        || (Alnum(a.Number) is { Length: > 2 } n && n == Alnum(b.Number))
        || (a.Date is not null && a.Date == b.Date);

    /// <summary>
    /// Candidate line pairs: same absolute amount and date on two statements (blocking). The
    /// sign is left out because OCR drops a degraded minus sign far more often than two
    /// statements show the same transfer in opposite directions on one day.
    /// </summary>
    public static bool LineCandidates(StatementEntry a, StatementEntry b) =>
        a.Id[..a.Id.IndexOf('#', StringComparison.Ordinal)]
            != b.Id[..b.Id.IndexOf('#', StringComparison.Ordinal)]
        && a.Amount is { } x
        && b.Amount is { } y
        && SameAbs(x, y)
        && a.Date is not null
        && a.Date == b.Date;

    private static bool SameAbs(Money a, Money b) =>
        a.Currency == b.Currency && Math.Abs(a.Minor) == Math.Abs(b.Minor);

    /// <summary>
    /// Candidate payments: an amount within 1 % or the number in the reference (or the
    /// counterparty), booked in the window.
    /// </summary>
    public static bool PaymentCandidates(Evidence e, StatementEntry s)
    {
        if (
            e.Date is { } d
            && s.Date is { } b
            && (b.DayNumber - d.DayNumber < MinDays || b.DayNumber - d.DayNumber > MaxDays)
        )
        {
            return false;
        }

        var amount = AmountLevel(e.Gross, s.Amount) is "equal" or "near";
        var number = Alnum(e.Number);
        return amount
            || (
                number.Length >= 3
                && (Alnum(s.Counterparty) + Alnum(s.Reference)).Contains(
                    number,
                    StringComparison.Ordinal
                )
            );
    }

    private static List<IReadOnlyList<string>> Components(
        IReadOnlyList<string> ids,
        IEnumerable<(int A, int B)> edges
    )
    {
        var parent = Enumerable.Range(0, ids.Count).ToArray();
        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        foreach (var (a, b) in edges)
        {
            var (ra, rb) = (Find(a), Find(b));
            if (ra != rb)
            {
                parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
            }
        }

        return
        [
            .. Enumerable
                .Range(0, ids.Count)
                .GroupBy(Find)
                .OrderBy(g => g.Key)
                .Select(g => (IReadOnlyList<string>)[.. g.Select(i => ids[i])]),
        ];
    }

    /// <summary>
    /// Groups the evidence and the lines, then assigns each evidence group at most one line
    /// group and each line group at most one evidence group, best score first.
    /// </summary>
    public static Reconciliation Run(
        ReconcilerModel model,
        IReadOnlyList<Evidence> evidence,
        IReadOnlyList<StatementEntry> lines
    )
    {
        var evidenceEdges = new List<(int, int)>();
        for (var i = 0; i < evidence.Count; i++)
        {
            for (var j = i + 1; j < evidence.Count; j++)
            {
                if (
                    EvidenceCandidates(evidence[i], evidence[j])
                    && model.Evidence.Score(CompareEvidence(evidence[i], evidence[j]))
                        >= model.Evidence.Threshold
                )
                {
                    evidenceEdges.Add((i, j));
                }
            }
        }

        var lineEdges = new List<(int, int)>();
        for (var i = 0; i < lines.Count; i++)
        {
            for (var j = i + 1; j < lines.Count; j++)
            {
                if (
                    LineCandidates(lines[i], lines[j])
                    && model.Lines.Score(CompareLines(lines[i], lines[j])) >= model.Lines.Threshold
                )
                {
                    lineEdges.Add((i, j));
                }
            }
        }

        var groups = Components([.. evidence.Select(e => e.Id)], evidenceEdges);
        var lineGroups = Components([.. lines.Select(l => l.Id)], lineEdges);
        var evidenceById = evidence.ToDictionary(e => e.Id, StringComparer.Ordinal);
        var lineById = lines.ToDictionary(l => l.Id, StringComparer.Ordinal);
        var scored = new List<(int G, int L, double S)>();
        for (var g = 0; g < groups.Count; g++)
        {
            for (var l = 0; l < lineGroups.Count; l++)
            {
                double best = double.NegativeInfinity;
                foreach (var e in groups[g])
                {
                    foreach (var s in lineGroups[l])
                    {
                        var (ev, line) = (evidenceById[e], lineById[s]);
                        if (PaymentCandidates(ev, line))
                        {
                            best = Math.Max(best, model.Payment.Score(ComparePayment(ev, line)));
                        }
                    }
                }

                if (best >= model.Payment.Threshold)
                {
                    scored.Add((g, l, best));
                }
            }
        }

        var usedG = new HashSet<int>();
        var usedL = new HashSet<int>();
        var matches = new List<PaymentMatch>();
        foreach (
            var (g, l, s) in scored.OrderByDescending(x => x.S).ThenBy(x => x.G).ThenBy(x => x.L)
        )
        {
            if (usedG.Add(g))
            {
                if (usedL.Add(l))
                {
                    matches.Add(new PaymentMatch(g, l, Math.Round(s, 6), MatchKind.OneToOne));
                }
                else
                {
                    usedG.Remove(g);
                }
            }
        }

        SumMatches(model, groups, lineGroups, evidenceById, lineById, usedG, usedL, matches);
        UnpricedMatches(model, groups, lineGroups, evidenceById, lineById, usedG, usedL, matches);
        return new Reconciliation(
            groups,
            lineGroups,
            [.. matches.OrderBy(m => m.EvidenceGroup).ThenBy(m => m.LineGroup)]
        );
    }

    /// <summary>Most transfers of one partial payment, or transactions of one combined transfer.</summary>
    public const int MaxSumParts = 3;

    /// <summary>Candidates considered per subset search, closest in time first.</summary>
    private const int MaxSumCandidates = 12;

    /// <summary>
    /// Partial and combined payments among what the one-to-one assignment left over: subsets
    /// of 2–<see cref="MaxSumParts"/> whose amounts sum exactly to the other side, each part
    /// linked to it by name or by the document number in the reference, inside the date window.
    /// </summary>
    private static void SumMatches(
        ReconcilerModel model,
        List<IReadOnlyList<string>> groups,
        List<IReadOnlyList<string>> lineGroups,
        Dictionary<string, Evidence> evidenceById,
        Dictionary<string, StatementEntry> lineById,
        HashSet<int> usedG,
        HashSet<int> usedL,
        List<PaymentMatch> matches
    )
    {
        Evidence? Rep(int g) =>
            groups[g]
                .Select(id => evidenceById[id])
                .FirstOrDefault(e => e.Gross is not null && e.Date is not null);
        StatementEntry? Line(int l) =>
            lineGroups[l]
                .Select(id => lineById[id])
                .FirstOrDefault(x => x.Amount is not null && x.Date is not null);

        bool Linked(Evidence e, StatementEntry s)
        {
            var c = ComparePayment(e, s);
            return (c[2] is "high" or "some" || c[3] == "contains")
                && s.Date!.Value.DayNumber - e.Date!.Value.DayNumber is >= MinDays and <= MaxDays;
        }

        // Strong links (the name matches, or the reference holds the number) are tried before
        // weak ones (one shared name token), so that many transfers to a namesake within a
        // few weeks cannot push the real parts out of the candidates.
        int Weak(Evidence e, StatementEntry s)
        {
            var c = ComparePayment(e, s);
            return c[2] == "high" || c[3] == "contains" ? 0 : 1;
        }

        // A one-to-one match found through the number in the reference may be one part of a
        // partial or combined payment: complete it with unmatched parts of the remainder.
        foreach (var m in matches.ToList())
        {
            if (Rep(m.EvidenceGroup) is not { } e0 || Line(m.LineGroup) is not { } s0)
            {
                continue;
            }

            var (gross, paid) = (Math.Abs(e0.Gross!.Value.Minor), Math.Abs(s0.Amount!.Value.Minor));
            if (gross == paid || e0.Gross.Value.Currency != s0.Amount.Value.Currency)
            {
                continue;
            }

            if (paid < gross)
            {
                // Partial: more lines for this evidence.
                var others = Enumerable
                    .Range(0, lineGroups.Count)
                    .Where(l => !usedL.Contains(l))
                    .Select(l => (L: l, S: Line(l)))
                    .Where(x =>
                        x.S is { } s
                        && s.Amount!.Value.Currency == e0.Gross.Value.Currency
                        && s.Amount.Value.Minor != 0
                        && Linked(e0, s)
                    )
                    .OrderBy(x => Weak(e0, x.S!))
                    .ThenBy(x => Math.Abs(x.S!.Date!.Value.DayNumber - e0.Date!.Value.DayNumber))
                    .ThenBy(x => x.L)
                    .Take(MaxSumCandidates)
                    .ToList();
                var subset = FindSubset(
                    others.Select(x => x.S!.Amount!.Value.Minor).ToList(),
                    gross - paid,
                    1,
                    MaxSumParts - 1
                );
                if (subset is null)
                {
                    continue;
                }

                matches[matches.IndexOf(m)] = m with { Kind = MatchKind.Partial };
                foreach (var i in subset)
                {
                    var (l, line) = others[i];
                    usedL.Add(l);
                    matches.Add(
                        new PaymentMatch(
                            m.EvidenceGroup,
                            l,
                            Math.Round(model.Payment.Score(ComparePayment(e0, line!)), 6),
                            MatchKind.Partial
                        )
                    );
                }
            }
            else
            {
                // Combined: more evidence for this line.
                var others = Enumerable
                    .Range(0, groups.Count)
                    .Where(g => !usedG.Contains(g))
                    .Select(g => (G: g, E: Rep(g)))
                    .Where(x =>
                        x.E is { } e
                        && e.Gross!.Value.Currency == s0.Amount.Value.Currency
                        && e.Gross.Value.Minor != 0
                        && Linked(e, s0)
                    )
                    .OrderBy(x => Weak(x.E!, s0))
                    .ThenBy(x => Math.Abs(s0.Date!.Value.DayNumber - x.E!.Date!.Value.DayNumber))
                    .ThenBy(x => x.G)
                    .Take(MaxSumCandidates)
                    .ToList();
                var subset = FindSubset(
                    others.Select(x => x.E!.Gross!.Value.Minor).ToList(),
                    paid - gross,
                    1,
                    MaxSumParts - 1
                );
                if (subset is null)
                {
                    continue;
                }

                matches[matches.IndexOf(m)] = m with { Kind = MatchKind.Combined };
                foreach (var i in subset)
                {
                    var (g, e) = others[i];
                    usedG.Add(g);
                    matches.Add(
                        new PaymentMatch(
                            g,
                            m.LineGroup,
                            Math.Round(model.Payment.Score(ComparePayment(e!, s0)), 6),
                            MatchKind.Combined
                        )
                    );
                }
            }
        }

        // Partial: one evidence group, several lines.
        for (var g = 0; g < groups.Count; g++)
        {
            if (usedG.Contains(g) || Rep(g) is not { } e)
            {
                continue;
            }

            var target = Math.Abs(e.Gross!.Value.Minor);
            var candidates = Enumerable
                .Range(0, lineGroups.Count)
                .Where(l => !usedL.Contains(l))
                .Select(l => (L: l, S: Line(l)))
                .Where(x =>
                    x.S is { } s
                    && s.Amount!.Value.Currency == e.Gross.Value.Currency
                    && Math.Abs(s.Amount.Value.Minor) < target
                    && s.Amount.Value.Minor != 0
                    && Linked(e, s)
                )
                .OrderBy(x => Weak(e, x.S!))
                .ThenBy(x => Math.Abs(x.S!.Date!.Value.DayNumber - e.Date!.Value.DayNumber))
                .ThenBy(x => x.L)
                .Take(MaxSumCandidates)
                .ToList();
            var subset = FindSubset(
                candidates.Select(x => x.S!.Amount!.Value.Minor).ToList(),
                target
            );
            if (subset is null)
            {
                continue;
            }

            usedG.Add(g);
            foreach (var i in subset)
            {
                var (l, line) = candidates[i];
                usedL.Add(l);
                matches.Add(
                    new PaymentMatch(
                        g,
                        l,
                        Math.Round(model.Payment.Score(ComparePayment(e, line!)), 6),
                        MatchKind.Partial
                    )
                );
            }
        }

        // Combined: one line group, several evidence groups.
        for (var l = 0; l < lineGroups.Count; l++)
        {
            if (usedL.Contains(l) || Line(l) is not { } s)
            {
                continue;
            }

            var target = Math.Abs(s.Amount!.Value.Minor);
            var candidates = Enumerable
                .Range(0, groups.Count)
                .Where(g => !usedG.Contains(g))
                .Select(g => (G: g, E: Rep(g)))
                .Where(x =>
                    x.E is { } e
                    && e.Gross!.Value.Currency == s.Amount.Value.Currency
                    && Math.Abs(e.Gross.Value.Minor) < target
                    && e.Gross.Value.Minor != 0
                    && Linked(e, s)
                )
                .OrderBy(x => Weak(x.E!, s))
                .ThenBy(x => Math.Abs(s.Date!.Value.DayNumber - x.E!.Date!.Value.DayNumber))
                .ThenBy(x => x.G)
                .Take(MaxSumCandidates)
                .ToList();
            var subset = FindSubset(
                candidates.Select(x => x.E!.Gross!.Value.Minor).ToList(),
                target
            );
            if (subset is null)
            {
                continue;
            }

            usedL.Add(l);
            foreach (var i in subset)
            {
                var (g, e) = candidates[i];
                usedG.Add(g);
                matches.Add(
                    new PaymentMatch(
                        g,
                        l,
                        Math.Round(model.Payment.Score(ComparePayment(e!, s)), 6),
                        MatchKind.Combined
                    )
                );
            }
        }
    }

    /// <summary>
    /// Evidence whose amount cannot be compared with a transfer, because no amount was read
    /// or because it is in a foreign currency and the statement books euros, is matched to
    /// the one unmatched transfer strongly linked to it (the name matches, or the reference
    /// holds the number) inside the date window and scored above the threshold; with none
    /// or several, it stays unmatched.
    /// Statements without a reference column (and without exchange rates) leave no other
    /// link for such evidence.
    /// </summary>
    private static void UnpricedMatches(
        ReconcilerModel model,
        List<IReadOnlyList<string>> groups,
        List<IReadOnlyList<string>> lineGroups,
        Dictionary<string, Evidence> evidenceById,
        Dictionary<string, StatementEntry> lineById,
        HashSet<int> usedG,
        HashSet<int> usedL,
        List<PaymentMatch> matches
    )
    {
        StatementEntry? Line(int l) =>
            lineGroups[l]
                .Select(id => lineById[id])
                .FirstOrDefault(x => x.Amount is not null && x.Date is not null);

        // Claims per line group, so that a transfer two such groups could take goes to neither.
        var claims = new List<(int G, int L, double S)>();
        for (var g = 0; g < groups.Count; g++)
        {
            if (usedG.Contains(g))
            {
                continue;
            }

            var members = groups[g].Select(id => evidenceById[id]).ToList();
            var dated = members.Where(e => e.Date is not null).ToList();
            if (dated.Count == 0)
            {
                continue;
            }

            var found = new List<(int L, double S)>();
            for (var l = 0; l < lineGroups.Count; l++)
            {
                if (usedL.Contains(l) || Line(l) is not { } s)
                {
                    continue;
                }

                // Only where no member's amount can be compared with the transfer.
                if (members.Any(m => AmountLevel(m.Gross, s.Amount) is not ("na" or "currency")))
                {
                    continue;
                }

                // The best-linked copy speaks for the group (one copy's name may be misread).
                var best = dated
                    .Where(e =>
                        s.Date!.Value.DayNumber - e.Date!.Value.DayNumber
                            is >= MinDays
                                and <= MaxDays
                        && ComparePayment(e, s) is var c
                        && (c[2] == "high" || c[3] == "contains")
                    )
                    .Select(e => model.Payment.Score(ComparePayment(e, s)))
                    .DefaultIfEmpty(double.NegativeInfinity)
                    .Max();
                if (best >= model.Payment.Threshold)
                {
                    found.Add((l, best));
                }
            }

            if (found.Count == 1)
            {
                claims.Add((g, found[0].L, found[0].S));
            }
        }

        foreach (var (g, l, score) in claims)
        {
            if (claims.Count(c => c.L == l) == 1)
            {
                usedG.Add(g);
                usedL.Add(l);
                matches.Add(new PaymentMatch(g, l, Math.Round(score, 6), MatchKind.OneToOne));
            }
        }
    }

    /// <summary>
    /// The first subset (by size, then lexicographic order of indices) of 2–<see cref="MaxSumParts"/>
    /// values whose absolute values sum to <paramref name="target"/>; null if none, or if more
    /// than one subset of that size fits (ambiguous).
    /// </summary>
    internal static IReadOnlyList<int>? FindSubset(
        IReadOnlyList<long> values,
        long target,
        int minSize = 2,
        int maxSize = MaxSumParts
    )
    {
        var abs = values.Select(Math.Abs).ToArray();
        for (var size = minSize; size <= maxSize; size++)
        {
            List<int>? found = null;
            var count = 0;
            var stack = new List<int>();

            void Search(int start, long sum)
            {
                if (count > 1)
                {
                    return;
                }

                if (stack.Count == size)
                {
                    if (sum == target)
                    {
                        count++;
                        found ??= [.. stack];
                    }

                    return;
                }

                for (var i = start; i < abs.Length; i++)
                {
                    if (sum + abs[i] > target)
                    {
                        continue;
                    }

                    stack.Add(i);
                    Search(i + 1, sum + abs[i]);
                    stack.RemoveAt(stack.Count - 1);
                }
            }

            Search(0, 0);
            if (count == 1)
            {
                return found;
            }

            if (count > 1)
            {
                return null;
            }
        }

        return null;
    }
}

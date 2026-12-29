using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MusicianTax.Classification;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>Truth and prediction of one document (<c>classification-&lt;label&gt;-documents.jsonl</c>).</summary>
public sealed record ClassificationRow
{
    public required string DocumentId { get; init; }

    public required string World { get; init; }

    public required string Split { get; init; }

    public required string Kind { get; init; }

    public required string Severity { get; init; }

    public required string Family { get; init; }

    public required string TruthClass { get; init; }

    public required string TruthSubtype { get; init; }

    public string? TruthDirection { get; init; }

    public string? TruthPurpose { get; init; }

    public string? TruthVat { get; init; }

    /// <summary>The final class, <c>unknown</c> if out of scope.</summary>
    public required string Class { get; init; }

    /// <summary>The in-scope class (e-invoice rule or class head), ignoring the out-of-scope decision.</summary>
    public required string ClassClosed { get; init; }

    public required string Subtype { get; init; }

    public required string Direction { get; init; }

    public string? Purpose { get; init; }

    public required string Vat { get; init; }

    public required double Similarity { get; init; }

    /// <summary>The similarity threshold of the predicted class (D47); <c>null</c>: the model's single threshold.</summary>
    public double? Threshold { get; init; }

    /// <summary>Words that read as an amount (D41).</summary>
    public int Amounts { get; init; }

    /// <summary>The out-of-scope decision (similarity or amount rule).</summary>
    public bool OutOfScope { get; init; }

    public required double MaxClassScore { get; init; }

    public required bool FromEInvoice { get; init; }

    public required IReadOnlyList<string> Review { get; init; }
}

/// <summary>Out-of-scope metrics (DESIGN.md §7.4.5).</summary>
public sealed record OutOfScopeMetrics
{
    public required int InScope { get; init; }

    public required int Unknown { get; init; }

    public required double Threshold { get; init; }

    /// <summary>The lower thresholds of some predicted classes (D47).</summary>
    public IReadOnlyDictionary<string, double> ClassThresholds { get; init; } =
        new SortedDictionary<string, double>(StringComparer.Ordinal);

    /// <summary>The fewest amounts an in-scope document prints (D41; 0: no rule).</summary>
    public int MinAmounts { get; init; }

    /// <summary>Share of in-scope documents accepted (similarity and amount rule).</summary>
    public double? InScopeAccepted { get; init; }

    /// <summary>Share of unknown documents rejected (similarity or amount rule).</summary>
    public double? UnknownRecall { get; init; }

    /// <summary>Share of in-scope documents accepted by the similarity threshold alone.</summary>
    public double? InScopeAcceptedSimilarityOnly { get; init; }

    /// <summary>Share of unknown documents rejected by the similarity threshold alone.</summary>
    public double? UnknownRecallSimilarityOnly { get; init; }

    public double? Auroc { get; init; }

    /// <summary>Unknown recall when 95 % of the in-scope documents are kept (threshold from these scores).</summary>
    public double? UnknownRecallAt95InScope { get; init; }

    /// <summary>Diagnostic only: AUROC of the maximum class score.</summary>
    public double? AurocMaxClassScore { get; init; }
}

/// <summary><c>reports/classification-&lt;label&gt;.json</c>.</summary>
public sealed record ClassificationReport
{
    public required string Dataset { get; init; }

    public required string Label { get; init; }

    public required string ModelVersion { get; init; }

    public required bool Fusion { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Documents { get; init; }

    public required double Seconds { get; init; }

    /// <summary>Head → stratum (<c>all</c>, <c>split=…</c>, <c>kind=…</c>, …) → metrics.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlyDictionary<string, HeadMetrics>
    > Heads { get; init; }

    public required OutOfScopeMetrics OutOfScope { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<ClassificationRow> Rows { get; init; } = [];

    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(
            Path.Combine(dir, $"classification-{Label}-documents.jsonl"),
            Json.ToJsonLines(Rows)
        );
        File.WriteAllBytes(Path.Combine(dir, $"classification-{Label}.json"), Json.ToBytes(this));
        File.WriteAllText(
            Path.Combine(dir, $"classification-{Label}.md"),
            ToMarkdown(),
            new UTF8Encoding(false)
        );
    }

    private static string ClassThresholdText(OutOfScopeMetrics o) =>
        o.ClassThresholds.Count == 0
            ? ""
            : " ("
                + string.Join(
                    ", ",
                    o.ClassThresholds.Select(kv =>
                        $"{kv.Key} {kv.Value.ToString("F4", CultureInfo.InvariantCulture)}"
                    )
                )
                + ")";

    public string ToMarkdown()
    {
        var inv = CultureInfo.InvariantCulture;
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("F2", CultureInfo.InvariantCulture) : "–";
        static string I(IReadOnlyList<double>? v) =>
            v is { Count: 2 } ? $"[{P(v[0])}, {P(v[1])}]" : "";
        var sb = new StringBuilder();
        sb.Append(inv, $"# Classification evaluation: {Label} on {Dataset}\n\n");
        sb.Append(
            inv,
            $"Model `{ModelVersion}`{(Fusion ? " (fusion)" : " (linear)")}, splits {string.Join(", ", Splits)}; {Documents} documents, {Seconds:F0} s.\n"
        );
        sb.Append(
            "Scores are on synthetic data and are an upper bound for real documents. Intervals: 95 % bootstrap over worlds.\n\n"
        );
        sb.Append(
            "## Heads\n\n| Head | Stratum | Documents | Accuracy | Macro-F1 |\n|---|---|---:|---:|---:|\n"
        );
        foreach (var (head, strata) in Heads)
        {
            foreach (
                var (name, m) in strata.Where(kv =>
                    kv.Key == "all" || kv.Key.StartsWith("split=", StringComparison.Ordinal)
                )
            )
            {
                sb.Append(
                    inv,
                    $"| {head} | {name} | {m.Documents} | {P(m.Accuracy)} {I(m.AccuracyInterval)} | {P(m.MacroF1)} {I(m.MacroF1Interval)} |\n"
                );
            }
        }

        var o = OutOfScope;
        sb.Append(
            inv,
            $"\n## Out of scope\n\nIn scope {o.InScope}, unknown {o.Unknown}; similarity threshold {o.Threshold:F4}{ClassThresholdText(o)}, at least {o.MinAmounts} amount(s) (D36, D41, D47).\n\n"
        );
        sb.Append("| Metric | Value |\n|---|---:|\n");
        sb.Append(inv, $"| in-scope documents accepted | {P(o.InScopeAccepted)} |\n");
        sb.Append(inv, $"| unknown documents rejected (recall) | {P(o.UnknownRecall)} |\n");
        sb.Append(
            inv,
            $"| in-scope documents accepted, similarity only | {P(o.InScopeAcceptedSimilarityOnly)} |\n"
        );
        sb.Append(
            inv,
            $"| unknown documents rejected, similarity only | {P(o.UnknownRecallSimilarityOnly)} |\n"
        );
        sb.Append(inv, $"| AUROC (similarity) | {P(o.Auroc)} |\n");
        sb.Append(
            inv,
            $"| unknown recall when 95 % of in-scope documents are kept | {P(o.UnknownRecallAt95InScope)} |\n"
        );
        sb.Append(
            inv,
            $"| AUROC of the maximum class score (diagnostic) | {P(o.AurocMaxClassScore)} |\n"
        );

        foreach (var (head, strata) in Heads)
        {
            sb.Append(
                inv,
                $"\n## {head}: strata\n\n| Stratum | Documents | Accuracy | Macro-F1 |\n|---|---:|---:|---:|\n"
            );
            foreach (
                var (name, m) in strata.Where(kv =>
                    kv.Key != "all" && !kv.Key.StartsWith("split=", StringComparison.Ordinal)
                )
            )
            {
                sb.Append(inv, $"| {name} | {m.Documents} | {P(m.Accuracy)} | {P(m.MacroF1)} |\n");
            }

            if (strata.TryGetValue("all", out var all) && all.Labels is { } labels)
            {
                sb.Append(
                    inv,
                    $"\n| {head} | Support | Precision | Recall | F1 |\n|---|---:|---:|---:|---:|\n"
                );
                foreach (var (l, m) in labels.Where(kv => kv.Value.Support > 0))
                {
                    sb.Append(
                        inv,
                        $"| {l} | {m.Support} | {P(m.Precision)} | {P(m.Recall)} | {P(m.F1)} |\n"
                    );
                }

                if (all.Confusion is { } confusion)
                {
                    var errors = confusion
                        .SelectMany(t =>
                            t.Value.Where(p => p.Key != t.Key)
                                .Select(p => (Truth: t.Key, Pred: p.Key, N: p.Value))
                        )
                        .OrderByDescending(e => e.N)
                        .ThenBy(e => e.Truth, StringComparer.Ordinal)
                        .Take(10)
                        .ToList();
                    if (errors.Count > 0)
                    {
                        sb.Append("\nMost frequent confusions: ");
                        sb.Append(
                            string.Join(", ", errors.Select(e => $"{e.Truth} → {e.Pred} ({e.N})"))
                        );
                        sb.Append('\n');
                    }
                }
            }
        }

        return sb.ToString();
    }
}

/// <summary>What to evaluate.</summary>
public sealed record ClassificationRequest
{
    public required string DatasetDir { get; init; }

    public required string IngestedDir { get; init; }

    public required string ModelDir { get; init; }

    public IReadOnlyList<string> Splits { get; init; } = [];

    /// <summary>Score the linear heads only (M1), even if the model has fusion heads.</summary>
    public bool LinearOnly { get; init; }

    public required string Label { get; init; }

    public int? Threads { get; init; }

    /// <summary>For development: leave out documents without an ingested record instead of failing.</summary>
    public bool SkipMissing { get; init; }
}

/// <summary><c>mtax classify eval</c> (DESIGN.md §7.4.8).</summary>
public static class ClassificationEvaluator
{
    public static ClassificationReport Run(
        ClassificationRequest request,
        Action<string>? progress = null
    )
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var data = DatasetLabels.Load(request.DatasetDir, request.Splits);
        using var model = ClassifierModel.Load(request.ModelDir, useFusion: !request.LinearOnly);
        var classifier = new DocumentClassifier(model);
        var rows = new ConcurrentBag<ClassificationRow>();
        var missing = new ConcurrentBag<string>();
        var done = 0;
        Parallel.ForEach(
            data.Documents,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = request.Threads ?? Environment.ProcessorCount,
            },
            d =>
            {
                var path = Path.Combine(request.IngestedDir, d.Id + ".json");
                if (!File.Exists(path))
                {
                    missing.Add(d.Id);
                    return;
                }

                var doc = Json.Read<IngestedDocument>(path);
                var result = classifier.Classify(
                    doc,
                    data.ProfilesByWorld.GetValueOrDefault(d.WorldId)
                );
                var t = data.Labels[d.Id];
                rows.Add(
                    new ClassificationRow
                    {
                        DocumentId = d.Id,
                        World = d.WorldId,
                        Split = d.Split,
                        Kind = t.Kind,
                        Severity = t.Severity,
                        Family = t.Family,
                        TruthClass = t.Class,
                        TruthSubtype = t.Subtype,
                        TruthDirection = t.Direction,
                        TruthPurpose = t.Purpose,
                        TruthVat = t.VatStatement,
                        Class = result.Class,
                        ClassClosed = result.FromEInvoice ? "invoice" : result.ClassHead.Value,
                        Subtype = result.Subtype.Value,
                        Direction = result.Direction.Value,
                        Purpose = result.Purpose?.Value,
                        Vat = result.PrintedVatTreatment.Value,
                        Similarity = result.OutOfScope.Similarity,
                        Threshold = result.OutOfScope.Threshold,
                        Amounts = result.OutOfScope.Amounts,
                        OutOfScope = result.OutOfScope.IsOutOfScope,
                        MaxClassScore = result.ClassHead.Scores[0].Score,
                        FromEInvoice = result.FromEInvoice,
                        Review = result.Review,
                    }
                );
                var n = Interlocked.Increment(ref done);
                if (n % 100 == 0)
                {
                    progress?.Invoke($"{n}/{data.Documents.Count} documents");
                }
            }
        );
        if (!missing.IsEmpty && !request.SkipMissing)
        {
            throw new InvalidOperationException(
                $"{missing.Count} documents have no ingested record in {request.IngestedDir} (run `mtax ingest batch`); first: {missing.Order(StringComparer.Ordinal).First()}"
            );
        }

        var ordered = rows.OrderBy(r => r.DocumentId, StringComparer.Ordinal).ToList();
        return new ClassificationReport
        {
            Dataset = Json.Read<DatasetManifest>(
                Path.Combine(request.DatasetDir, "dataset.json")
            ).Name,
            Label = request.Label,
            ModelVersion = model.Spec.ModelVersion,
            Fusion = model.Fusion is not null,
            Splits =
                request.Splits.Count > 0
                    ? request.Splits
                    : [.. ordered.Select(r => r.Split).Distinct().Order(StringComparer.Ordinal)],
            Documents = ordered.Count,
            Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1),
            Heads = Heads(ordered),
            OutOfScope = OutOfScope(
                ordered,
                model.Spec.OutOfScope.Threshold,
                model.Spec.OutOfScope.MinAmounts
            ) with
            {
                ClassThresholds = new SortedDictionary<string, double>(
                    model
                        .Spec.OutOfScope.ClassThresholds.Where(kv =>
                            kv.Value < model.Spec.OutOfScope.Threshold
                        )
                        .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal),
                    StringComparer.Ordinal
                ),
            },
            Rows = ordered,
        };
    }

    internal static SortedDictionary<string, IReadOnlyDictionary<string, HeadMetrics>> Heads(
        IReadOnlyList<ClassificationRow> rows
    )
    {
        var inScope = rows.Where(r => r.TruthClass != DocumentClassifier.Unknown).ToList();
        var heads = new (
            string Name,
            IReadOnlyList<ClassificationRow> Rows,
            Func<ClassificationRow, (string, string)?> Pair
        )[]
        {
            ("class", inScope, r => (r.TruthClass, r.ClassClosed)),
            ("subtype", inScope, r => (r.TruthSubtype, r.Subtype)),
            ("direction", inScope, r => r.TruthDirection is { } t ? (t, r.Direction) : null),
            ("purpose", inScope, r => r.TruthPurpose is { } t ? (t, r.Purpose ?? "none") : null),
            ("printed_vat_treatment", rows, r => r.TruthVat is { } t ? (t, r.Vat) : null),
            ("class_open_set", rows, r => (r.TruthClass, r.Class)),
        };
        var result = new SortedDictionary<string, IReadOnlyDictionary<string, HeadMetrics>>(
            StringComparer.Ordinal
        );
        foreach (var (name, set, pair) in heads)
        {
            var strata = new SortedDictionary<string, HeadMetrics>(StringComparer.Ordinal);
            var all = set.Select(r => (Row: r, Pair: pair(r)))
                .Where(x => x.Pair is not null)
                .ToList();
            IReadOnlyList<(string, string, string)> Rows(
                IEnumerable<(ClassificationRow Row, (string, string)? Pair)> xs
            ) => [.. xs.Select(x => (x.Pair!.Value.Item1, x.Pair!.Value.Item2, x.Row.World))];
            strata["all"] = ClassificationMetrics.Compute(Rows(all), details: true);
            foreach (var g in all.GroupBy(x => x.Row.Split))
            {
                strata["split=" + g.Key] = ClassificationMetrics.Compute(Rows(g), details: true);
            }

            foreach (
                var (key, select) in new (string, Func<ClassificationRow, string>)[]
                {
                    ("kind", r => r.Kind),
                    ("severity", r => r.Severity),
                    ("class", r => r.TruthClass),
                }
            )
            {
                foreach (var g in all.GroupBy(x => select(x.Row)))
                {
                    strata[$"{key}={g.Key}"] = ClassificationMetrics.Compute(
                        Rows(g),
                        details: false
                    );
                }
            }

            result[name] = strata;
        }

        return result;
    }

    internal static OutOfScopeMetrics OutOfScope(
        IReadOnlyList<ClassificationRow> rows,
        double threshold,
        int minAmounts = 0
    )
    {
        var inScope = rows.Where(r => r.TruthClass != DocumentClassifier.Unknown && !r.FromEInvoice)
            .ToList();
        var unknown = rows.Where(r => r.TruthClass == DocumentClassifier.Unknown).ToList();
        double? at95 = null;
        if (inScope.Count > 0 && unknown.Count > 0)
        {
            var sims = inScope.Select(r => r.Similarity).Order().ToArray();
            var t = sims[(int)Math.Floor(0.05 * (sims.Length - 1))];
            at95 = (double)unknown.Count(r => r.Similarity < t) / unknown.Count;
        }

        return new OutOfScopeMetrics
        {
            InScope = inScope.Count,
            Unknown = unknown.Count,
            Threshold = threshold,
            MinAmounts = minAmounts,
            InScopeAccepted =
                inScope.Count == 0
                    ? null
                    : (double)inScope.Count(r => !r.OutOfScope) / inScope.Count,
            UnknownRecall =
                unknown.Count == 0
                    ? null
                    : (double)unknown.Count(r => r.OutOfScope) / unknown.Count,
            InScopeAcceptedSimilarityOnly =
                inScope.Count == 0
                    ? null
                    : (double)inScope.Count(r => r.Similarity >= (r.Threshold ?? threshold))
                        / inScope.Count,
            UnknownRecallSimilarityOnly =
                unknown.Count == 0
                    ? null
                    : (double)unknown.Count(r => r.Similarity < (r.Threshold ?? threshold))
                        / unknown.Count,
            Auroc = ClassificationMetrics.Auroc([
                .. inScope
                    .Concat(unknown)
                    .Select(r => (-r.Similarity, r.TruthClass == DocumentClassifier.Unknown)),
            ]),
            UnknownRecallAt95InScope = at95,
            AurocMaxClassScore = ClassificationMetrics.Auroc([
                .. inScope
                    .Concat(unknown)
                    .Select(r => (-r.MaxClassScore, r.TruthClass == DocumentClassifier.Unknown)),
            ]),
        };
    }
}

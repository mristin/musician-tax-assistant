using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Classification;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>True positives, false positives and false negatives of field values.</summary>
public sealed record Counts(int Tp, int Fp, int Fn)
{
    public static readonly Counts Zero = new(0, 0, 0);

    public static Counts operator +(Counts a, Counts b) =>
        new(a.Tp + b.Tp, a.Fp + b.Fp, a.Fn + b.Fn);

    public double? Precision => Tp + Fp == 0 ? null : (double)Tp / (Tp + Fp);

    public double? Recall => Tp + Fn == 0 ? null : (double)Tp / (Tp + Fn);

    public double? F1 => Tp + Fp + Fn == 0 ? null : 2.0 * Tp / (2 * Tp + Fp + Fn);
}

/// <summary>Precision, recall and F1 of a field, column or stratum.</summary>
public sealed record ValueMetrics
{
    public required int Tp { get; init; }

    public required int Fp { get; init; }

    public required int Fn { get; init; }

    public double? Precision { get; init; }

    public double? Recall { get; init; }

    public double? F1 { get; init; }

    public IReadOnlyList<double>? F1Interval { get; init; }

    public static ValueMetrics Of(Counts c, IReadOnlyList<double>? interval = null) =>
        new()
        {
            Tp = c.Tp,
            Fp = c.Fp,
            Fn = c.Fn,
            Precision = R(c.Precision),
            Recall = R(c.Recall),
            F1 = R(c.F1),
            F1Interval = interval,
        };

    private static double? R(double? v) => v is { } x ? Math.Round(x, 5) : null;
}

/// <summary>The outcome of one header field of one document.</summary>
public sealed record FieldRow
{
    public required string DocumentId { get; init; }

    public required string Field { get; init; }

    public required string TruthState { get; init; }

    public required string PredictedState { get; init; }

    /// <summary>The predicted value is present and equals the annotation's present value.</summary>
    public required bool Correct { get; init; }

    /// <summary>For correct values: whether the evidence box overlaps the annotation's (IoU ≥ 0.5).</summary>
    public bool? EvidenceHit { get; init; }
}

/// <summary>The value counts of one document.</summary>
public sealed record DocumentOutcome
{
    public required string DocumentId { get; init; }

    public required string World { get; init; }

    public required string Split { get; init; }

    public required string Kind { get; init; }

    public required string Severity { get; init; }

    public required string Class { get; init; }

    public required string PredictedClass { get; init; }

    public required ExtractionSource Source { get; init; }

    public required IReadOnlyList<FieldRow> Fields { get; init; }

    /// <summary>Cell counts by <c>table.column</c>.</summary>
    public required IReadOnlyDictionary<string, Counts> Cells { get; init; }

    /// <summary>Exact-row counts by table (TP: matched rows).</summary>
    public required IReadOnlyDictionary<string, Counts> Rows { get; init; }

    public Counts Total()
    {
        var c = Counts.Zero;
        foreach (var f in Fields)
        {
            c += FieldCounts(f);
        }

        foreach (var v in Cells.Values)
        {
            c += v;
        }

        return c;
    }

    public static Counts FieldCounts(FieldRow f) =>
        new(
            f.Correct ? 1 : 0,
            f.PredictedState == FieldStates.Present && !f.Correct ? 1 : 0,
            f.TruthState == FieldStates.Present && !f.Correct ? 1 : 0
        );
}

/// <summary>The result of <c>mtax extract eval</c>.</summary>
public sealed record ExtractionReport
{
    public required string Dataset { get; init; }

    public required string Label { get; init; }

    public required string ModelVersion { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Documents { get; init; }

    public required double Seconds { get; init; }

    /// <summary>Micro-averaged over header values and table cells, with a bootstrap interval over worlds.</summary>
    public required ValueMetrics Headline { get; init; }

    public required ValueMetrics HeaderFields { get; init; }

    public required ValueMetrics TableCells { get; init; }

    public required IReadOnlyDictionary<string, ValueMetrics> Fields { get; init; }

    public required IReadOnlyDictionary<string, ValueMetrics> Columns { get; init; }

    public required IReadOnlyDictionary<string, ValueMetrics> ExactRows { get; init; }

    /// <summary>Truth state → predicted state → count, over all header fields.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlyDictionary<string, int>
    > States { get; init; }

    public required IReadOnlyDictionary<string, ValueMetrics> Strata { get; init; }

    /// <summary>Share of correct header values whose evidence overlaps the annotation's.</summary>
    public double? EvidenceHitRate { get; init; }

    public IReadOnlyList<DocumentOutcome> Outcomes { get; init; } = [];

    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, $"extraction-{Label}");
        File.WriteAllBytes(stem + ".json", Json.ToBytes(this with { Outcomes = [] }));
        File.WriteAllText(stem + ".md", ToMarkdown());
        File.WriteAllBytes(stem + "-documents.jsonl", Json.ToJsonLines(Outcomes));
    }

    public string ToMarkdown()
    {
        var sb = new StringBuilder();
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("0.00", CultureInfo.InvariantCulture) : "–";
        static string I(IReadOnlyList<double>? i) =>
            i is { Count: 2 } ? $" [{P(i[0])}, {P(i[1])}]" : "";
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"# Extraction evaluation: {Label} on {Dataset}"
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Model `{ModelVersion}`, splits {string.Join(", ", Splits)}; {Documents} documents, {Seconds} s."
        );
        sb.AppendLine(
            "Scores are on synthetic data and are an upper bound for real documents. Intervals: 95 % bootstrap over worlds."
        );
        sb.AppendLine();
        sb.AppendLine("| Scope | TP | FP | FN | Precision | Recall | F1 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        void Line(string name, ValueMetrics m) =>
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {name} | {m.Tp} | {m.Fp} | {m.Fn} | {P(m.Precision)} | {P(m.Recall)} | {P(m.F1)}{I(m.F1Interval)} |"
            );
        Line("**all values (headline)**", Headline);
        Line("header fields", HeaderFields);
        Line("table cells", TableCells);
        foreach (var (k, m) in Strata)
        {
            Line(k, m);
        }

        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Evidence: {P(EvidenceHitRate)} % of correct header values point to the annotated box (IoU ≥ 0.5)."
        );
        sb.AppendLine();
        sb.AppendLine("## Header fields");
        sb.AppendLine();
        sb.AppendLine("| Field | TP | FP | FN | Precision | Recall | F1 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (var (k, m) in Fields)
        {
            Line(k, m);
        }

        sb.AppendLine();
        sb.AppendLine("## Table cells (multiset per document)");
        sb.AppendLine();
        sb.AppendLine("| Column | TP | FP | FN | Precision | Recall | F1 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (var (k, m) in Columns)
        {
            Line(k, m);
        }

        sb.AppendLine();
        sb.AppendLine("## Exact rows");
        sb.AppendLine();
        sb.AppendLine("| Table | Matched | Extra | Missed | Precision | Recall | F1 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (var (k, m) in ExactRows)
        {
            Line(k, m);
        }

        sb.AppendLine();
        sb.AppendLine("## Field states (header fields)");
        sb.AppendLine();
        var states = FieldStates.All;
        sb.AppendLine("| Truth \\ predicted | " + string.Join(" | ", states) + " |");
        sb.AppendLine("|---|" + string.Concat(states.Select(_ => "---:|")));
        foreach (var t in states)
        {
            var row = States.GetValueOrDefault(t);
            sb.AppendLine(
                $"| {t} | "
                    + string.Join(
                        " | ",
                        states.Select(p =>
                            (row?.GetValueOrDefault(p) ?? 0).ToString(CultureInfo.InvariantCulture)
                        )
                    )
                    + " |"
            );
        }

        return sb.ToString();
    }
}

/// <summary>What to evaluate.</summary>
public sealed record ExtractionRequest
{
    public required string DatasetDir { get; init; }

    public required string IngestedDir { get; init; }

    public required string ClassifierDir { get; init; }

    /// <summary>The extractor; null evaluates the rules (M0).</summary>
    public string? ModelDir { get; init; }

    public IReadOnlyList<string> Splits { get; init; } = [];

    public required string Label { get; init; }

    public int? Threads { get; init; }

    public bool SkipMissing { get; init; }
}

/// <summary>Scores extracted fields against the annotations (DESIGN.md §7.5.6).</summary>
public static class ExtractionEvaluator
{
    /// <summary>Header fields that are scored: every header tag, the VAT statement and the currency.</summary>
    public static readonly IReadOnlyList<string> HeaderFields =
    [
        .. Tags.Names.Where(Tags.IsHeader),
        "printed_vat_treatment",
        "currency",
    ];

    private static readonly Dictionary<string, string[]> TableColumns = new(StringComparer.Ordinal)
    {
        ["line_items"] = ["description", "quantity", "unit_price", "vat_rate", "line_total"],
        ["vat_breakdown"] = ["rate", "net", "vat", "gross"],
        ["statement_lines"] = ["booking_date", "counterparty", "reference", "amount"],
    };

    public static ExtractionReport Run(ExtractionRequest request, Action<string>? progress = null)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var data = DatasetLabels.Load(request.DatasetDir, request.Splits);
        using var classifierModel = ClassifierModel.Load(request.ClassifierDir, useFusion: true);
        var classifier = new DocumentClassifier(classifierModel);
        using var model = request.ModelDir is null ? null : ExtractorModel.Load(request.ModelDir);
        var extractor = new DocumentExtractor(model);
        var outcomes = new ConcurrentBag<DocumentOutcome>();
        var missing = new ConcurrentBag<string>();
        var done = 0;
        var docs = data
            .Documents.Where(d => data.Labels[d.Id].Class != DocumentClassifier.Unknown)
            .ToList();
        Parallel.ForEach(
            docs,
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
                var profile = data.ProfilesByWorld.GetValueOrDefault(d.WorldId);
                var classified = classifier.Classify(doc, profile);
                var cls = ExtractionExport.ClosedClass(classified);
                var result = extractor.Extract(
                    doc,
                    cls,
                    profile,
                    subtype: classified.Subtype.Value
                );
                var annotation = Json.Read<DocumentAnnotation>(
                    Path.Combine(request.DatasetDir, "annotations", d.Id + ".json")
                );
                var t = data.Labels[d.Id];
                outcomes.Add(
                    Score(d.Id, annotation.Fields, result.Fields) with
                    {
                        World = d.WorldId,
                        Split = d.Split,
                        Kind = t.Kind,
                        Severity = t.Severity,
                        Class = t.Class,
                        PredictedClass = cls,
                        Source = result.Source,
                    }
                );
                var n = Interlocked.Increment(ref done);
                if (n % 100 == 0)
                {
                    progress?.Invoke($"{n}/{docs.Count} documents");
                }
            }
        );
        if (!missing.IsEmpty && !request.SkipMissing)
        {
            throw new InvalidOperationException(
                $"{missing.Count} documents have no ingested record in {request.IngestedDir} (run `mtax ingest batch`)."
            );
        }

        var ordered = outcomes.OrderBy(o => o.DocumentId, StringComparer.Ordinal).ToList();
        return Report(
            ordered,
            Json.Read<DatasetManifest>(Path.Combine(request.DatasetDir, "dataset.json")).Name,
            request.Label,
            extractor.ModelVersion,
            request.Splits.Count > 0
                ? request.Splits
                : [.. ordered.Select(o => o.Split).Distinct().Order(StringComparer.Ordinal)],
            Math.Round(clock.Elapsed.TotalSeconds, 1)
        );
    }

    internal static ExtractionReport Report(
        IReadOnlyList<DocumentOutcome> outcomes,
        string dataset,
        string label,
        string modelVersion,
        IReadOnlyList<string> splits,
        double seconds
    )
    {
        var fields = new SortedDictionary<string, ValueMetrics>(StringComparer.Ordinal);
        foreach (var f in HeaderFields)
        {
            var c = Counts.Zero;
            foreach (var o in outcomes)
            {
                foreach (var r in o.Fields.Where(r => r.Field == f))
                {
                    c += DocumentOutcome.FieldCounts(r);
                }
            }

            fields[f] = ValueMetrics.Of(c);
        }

        var columns = new SortedDictionary<string, ValueMetrics>(StringComparer.Ordinal);
        var rows = new SortedDictionary<string, ValueMetrics>(StringComparer.Ordinal);
        foreach (var (table, cols) in TableColumns)
        {
            foreach (var col in cols)
            {
                var key = $"{table}.{col}";
                columns[key] = ValueMetrics.Of(
                    Sum(outcomes.Select(o => o.Cells.GetValueOrDefault(key, Counts.Zero)))
                );
            }

            rows[table] = ValueMetrics.Of(
                Sum(outcomes.Select(o => o.Rows.GetValueOrDefault(table, Counts.Zero)))
            );
        }

        var states = new SortedDictionary<string, IReadOnlyDictionary<string, int>>(
            StringComparer.Ordinal
        );
        foreach (var g in outcomes.SelectMany(o => o.Fields).GroupBy(r => r.TruthState))
        {
            states[g.Key] = new SortedDictionary<string, int>(
                g.GroupBy(r => r.PredictedState).ToDictionary(x => x.Key, x => x.Count()),
                StringComparer.Ordinal
            );
        }

        var strata = new SortedDictionary<string, ValueMetrics>(StringComparer.Ordinal);
        foreach (
            var (name, key) in new (string, Func<DocumentOutcome, string>)[]
            {
                ("split", o => o.Split),
                ("kind", o => o.Kind),
                ("severity", o => o.Severity),
                ("class", o => o.Class),
            }
        )
        {
            foreach (var g in outcomes.GroupBy(key))
            {
                strata[$"{name}={g.Key}"] = ValueMetrics.Of(Sum(g.Select(o => o.Total())));
            }
        }

        var correct = outcomes
            .SelectMany(o => o.Fields)
            .Where(r => r.EvidenceHit is not null)
            .ToList();
        return new ExtractionReport
        {
            Dataset = dataset,
            Label = label,
            ModelVersion = modelVersion,
            Splits = splits,
            Documents = outcomes.Count,
            Seconds = seconds,
            Headline = ValueMetrics.Of(Sum(outcomes.Select(o => o.Total())), Bootstrap(outcomes)),
            HeaderFields = ValueMetrics.Of(
                Sum(outcomes.SelectMany(o => o.Fields).Select(DocumentOutcome.FieldCounts))
            ),
            TableCells = ValueMetrics.Of(Sum(outcomes.SelectMany(o => o.Cells.Values))),
            Fields = fields,
            Columns = columns,
            ExactRows = rows,
            States = states,
            Strata = strata,
            EvidenceHitRate =
                correct.Count == 0
                    ? null
                    : Math.Round(
                        (double)correct.Count(r => r.EvidenceHit == true) / correct.Count,
                        5
                    ),
            Outcomes = outcomes,
        };
    }

    /// <summary>Compares the fields of one document.</summary>
    public static DocumentOutcome Score(
        string documentId,
        DocumentFields truth,
        DocumentFields predicted
    )
    {
        var t = JsonSerializer.SerializeToNode(truth, Json.Compact)!.AsObject();
        var p = JsonSerializer.SerializeToNode(predicted, Json.Compact)!.AsObject();
        var rows = new List<FieldRow>();
        foreach (var f in HeaderFields)
        {
            var tf = t[f]!.AsObject();
            var pf = p[f]!.AsObject();
            var ts = (string)tf["state"]!;
            var ps = (string)pf["state"]!;
            var ok =
                ts == FieldStates.Present
                && ps == FieldStates.Present
                && Canon(tf["value"]) == Canon(pf["value"]);
            bool? hit = null;
            if (ok)
            {
                hit = EvidenceOverlaps(tf["evidence"], pf["evidence"]);
            }

            rows.Add(
                new FieldRow
                {
                    DocumentId = documentId,
                    Field = f,
                    TruthState = ts,
                    PredictedState = ps,
                    Correct = ok,
                    EvidenceHit = hit,
                }
            );
        }

        var cells = new SortedDictionary<string, Counts>(StringComparer.Ordinal);
        var exact = new SortedDictionary<string, Counts>(StringComparer.Ordinal);
        foreach (var (table, cols) in TableColumns)
        {
            // A truth row that shows no cell cannot be found; it is not scored.
            var truthRows = (t[table] as JsonArray ?? [])
                .Select(r => Row(r!.AsObject(), cols))
                .Where(r => r.Any(c => c is not null))
                .ToList();
            var predRows = (p[table] as JsonArray ?? [])
                .Select(r => Row(r!.AsObject(), cols))
                .ToList();
            foreach (var (col, k) in cols.Select((c, k) => (c, k)))
            {
                var tv = truthRows.Where(r => r[k] is not null).Select(r => r[k]!).ToList();
                var pv = predRows.Where(r => r[k] is not null).Select(r => r[k]!).ToList();
                if (tv.Count == 0 && pv.Count == 0)
                {
                    continue;
                }

                var tp = MultisetIntersection(tv, pv);
                cells[$"{table}.{col}"] = new Counts(tp, pv.Count - tp, tv.Count - tp);
            }

            if (truthRows.Count + predRows.Count == 0)
            {
                continue;
            }

            var used = new bool[predRows.Count];
            var matched = 0;
            foreach (var tr in truthRows)
            {
                for (var j = 0; j < predRows.Count; j++)
                {
                    if (used[j])
                    {
                        continue;
                    }

                    var pr = predRows[j];
                    if (Enumerable.Range(0, cols.Length).All(k => tr[k] is null || tr[k] == pr[k]))
                    {
                        used[j] = true;
                        matched++;
                        break;
                    }
                }
            }

            exact[table] = new Counts(matched, predRows.Count - matched, truthRows.Count - matched);
        }

        return new DocumentOutcome
        {
            DocumentId = documentId,
            World = "",
            Split = "",
            Kind = "",
            Severity = "",
            Class = "",
            PredictedClass = "",
            Source = ExtractionSource.Model,
            Fields = rows,
            Cells = cells,
            Rows = exact,
        };
    }

    /// <summary>The canonical text of a value (see <see cref="FieldCanon"/>).</summary>
    public static string? Canon(JsonNode? node) => FieldCanon.Of(node);

    private static string?[] Row(JsonObject row, string[] cols) =>
        [
            .. cols.Select(c =>
                row[c] is JsonObject o && (string?)o["state"] == FieldStates.Present
                    ? Canon(o["value"])
                    : null
            ),
        ];

    private static int MultisetIntersection(List<string> a, List<string> b)
    {
        var counts = a.GroupBy(x => x, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var n = 0;
        foreach (var x in b)
        {
            if (counts.TryGetValue(x, out var c) && c > 0)
            {
                counts[x] = c - 1;
                n++;
            }
        }

        return n;
    }

    private static bool EvidenceOverlaps(JsonNode? truth, JsonNode? predicted)
    {
        var t = truth?.Deserialize<List<EvidenceRef>>(Json.Compact) ?? [];
        var p = predicted?.Deserialize<List<EvidenceRef>>(Json.Compact) ?? [];
        return t.Any(a => p.Any(b => a.Page == b.Page && a.Box.IoU(b.Box) >= 0.5));
    }

    private static Counts Sum(IEnumerable<Counts> counts)
    {
        var c = Counts.Zero;
        foreach (var x in counts)
        {
            c += x;
        }

        return c;
    }

    private static double[]? Bootstrap(
        IReadOnlyList<DocumentOutcome> outcomes,
        int resamples = 1000
    )
    {
        var byWorld = outcomes
            .GroupBy(o => o.World)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => Sum(g.Select(o => o.Total())))
            .ToList();
        if (byWorld.Count == 0)
        {
            return null;
        }

        var f1 = new double[resamples];
        var state = 0x9E3779B97F4A7C15UL;
        for (var b = 0; b < resamples; b++)
        {
            var c = Counts.Zero;
            for (var i = 0; i < byWorld.Count; i++)
            {
                c += byWorld[
                    (int)(ClassificationMetrics.SplitMix(ref state) % (ulong)byWorld.Count)
                ];
            }

            f1[b] = c.F1 ?? 0;
        }

        Array.Sort(f1);
        return
        [
            Math.Round(ClassificationMetrics.Quantile(f1, 0.025), 5),
            Math.Round(ClassificationMetrics.Quantile(f1, 0.975), 5),
        ];
    }
}

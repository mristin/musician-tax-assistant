using System.Globalization;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>Metrics of one visibility bucket.</summary>
public sealed record BucketMetrics(
    long Tokens,
    long Chars,
    long CharEdits,
    double? Cer,
    long Words,
    long WordEdits,
    double? Wer,
    double? BoxRecall,
    double? ExactWordRate
);

/// <summary>Metrics of one stratum (e.g. <c>kind=raster|severity=medium</c>).</summary>
public sealed record StratumMetrics(
    int Documents,
    int Pages,
    IReadOnlyDictionary<string, BucketMetrics> Buckets,
    long PredictedWords,
    long InsertedWords,
    long InsertedChars,
    long RuleTokens
);

/// <summary>Accuracy of one field path.</summary>
public sealed record FieldMetrics(int Count, int Correct, double Accuracy);

/// <summary><c>reports/ingestion-&lt;engine&gt;.json</c>.</summary>
public sealed record EvaluationReport
{
    public required string Dataset { get; init; }

    public required string Engine { get; init; }

    public required string PipelineVersion { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Documents { get; init; }

    public required int Pages { get; init; }

    /// <summary>Wall-clock seconds of the run and ingestion seconds per page (summed over threads).</summary>
    public required double Seconds { get; init; }

    public required double SecondsPerPage { get; init; }

    public required IReadOnlyDictionary<string, StratumMetrics> Strata { get; init; }

    /// <summary>E-invoice fields of documents with XML, against the annotation.</summary>
    public required IReadOnlyDictionary<string, FieldMetrics> Fields { get; init; }

    /// <summary>Annotated page kind → how ingestion read the page → count.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlyDictionary<string, int>
    > PageSources { get; init; }

    public required int ProblemCount { get; init; }

    public required IReadOnlyList<string> Problems { get; init; }

    internal static EvaluationReport Build(
        string dataset,
        EvaluationRequest request,
        IReadOnlyList<DocumentResult> results,
        double seconds
    )
    {
        var strata = new SortedDictionary<string, (List<DocumentResult> Docs, PageCounts Counts)>(
            StringComparer.Ordinal
        );
        void Add(string key, DocumentResult r)
        {
            if (!strata.TryGetValue(key, out var s))
            {
                s = ([], new PageCounts());
                strata[key] = s;
            }

            s.Docs.Add(r);
            s.Counts.Add(r.Counts);
        }

        foreach (var r in results)
        {
            var kind = Snake(r.Doc.Kind.ToString());
            var severity = Snake((r.Doc.Degradation?.Severity ?? SeverityTier.None).ToString());
            Add("all", r);
            Add($"kind={kind}", r);
            Add($"kind={kind}|severity={severity}", r);
            Add($"class={Snake(r.Doc.Class.ToString())}", r);
            Add($"split={r.Doc.Split}", r);
        }

        // XML-only documents are annotated from their XML; hybrids from their PDF, which may
        // legitimately show other values (e.g. the unit price before a discount).
        var fieldRows = results
            .SelectMany(r =>
                r.Fields.Select(f =>
                    (
                        Group: r.Doc.File.EndsWith(".xml", StringComparison.Ordinal)
                            ? "xml"
                            : "hybrid",
                        f
                    )
                )
            )
            .ToList();
        var fields = fieldRows
            .GroupBy(x => $"{x.Group}/{x.f.Path}", StringComparer.Ordinal)
            .Concat(fieldRows.GroupBy(x => $"{x.Group}/(all)", StringComparer.Ordinal))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g => new FieldMetrics(
                    g.Count(),
                    g.Count(x => x.f.Correct),
                    Ratio(g.Count(x => x.f.Correct), g.Count()) ?? 0
                )
            );

        var pageSources = results
            .SelectMany(r => r.PageSources)
            .GroupBy(p => Snake(p.Truth.ToString()))
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToDictionary(
                g => g.Key,
                g =>
                    (IReadOnlyDictionary<string, int>)
                        g.GroupBy(p => Snake(p.Read.ToString()))
                            .OrderBy(x => x.Key, StringComparer.Ordinal)
                            .ToDictionary(x => x.Key, x => x.Count())
            );
        var problems = results.SelectMany(r => r.Problems).ToList();
        var pages = results.Sum(r => r.Pages);
        return new EvaluationReport
        {
            Dataset = dataset,
            Engine = request.Engine,
            PipelineVersion = Ingestion.Ingestor.PipelineVersion(request.Options),
            Splits = request.Splits.Count == 0 ? ["(all)"] : request.Splits,
            Documents = results.Count,
            Pages = pages,
            Seconds = Math.Round(seconds, 1),
            SecondsPerPage = pages == 0 ? 0 : Math.Round(results.Sum(r => r.Seconds) / pages, 3),
            Strata = strata.ToDictionary(
                kv => kv.Key,
                kv => Metrics(kv.Value.Docs, kv.Value.Counts)
            ),
            Fields = fields,
            PageSources = pageSources,
            ProblemCount = problems.Count,
            Problems = [.. problems.Order(StringComparer.Ordinal).Take(100)],
            DocumentRows =
            [
                .. results.Select(r =>
                {
                    var v = r.Counts.Buckets[Bucket.Visible];
                    return new DocumentRow(
                        r.Doc.Id,
                        r.Doc.Split,
                        Snake(r.Doc.Kind.ToString()),
                        Snake((r.Doc.Degradation?.Severity ?? SeverityTier.None).ToString()),
                        Snake(r.Doc.Class.ToString()),
                        r.Doc.Family,
                        v.Tokens,
                        v.Chars,
                        v.CharEdits,
                        v.BoxHits,
                        r.Counts.InsertedWords,
                        r.Counts.Buckets[Bucket.Degraded].Tokens,
                        Math.Round(r.Seconds, 3)
                    );
                }),
            ],
        };
    }

    private static StratumMetrics Metrics(List<DocumentResult> docs, PageCounts c) =>
        new(
            docs.Count,
            docs.Sum(d => d.Pages),
            c.Buckets.ToDictionary(
                kv => Snake(kv.Key.ToString()),
                kv =>
                {
                    var b = kv.Value;
                    return new BucketMetrics(
                        b.Tokens,
                        b.Chars,
                        b.CharEdits,
                        Ratio(b.CharEdits, b.Chars),
                        b.Words,
                        b.WordEdits,
                        Ratio(b.WordEdits, b.Words),
                        Ratio(b.BoxHits, b.Tokens),
                        Ratio(b.ExactWords, b.Tokens)
                    );
                }
            ),
            c.PredictedWords,
            c.InsertedWords,
            c.InsertedChars,
            c.RuleTokens
        );

    private static double? Ratio(long a, long b) => b == 0 ? null : Math.Round((double)a / b, 5);

    private static string Snake(string pascal)
    {
        var sb = new StringBuilder();
        foreach (var ch in pascal)
        {
            if (char.IsUpper(ch) && sb.Length > 0)
            {
                sb.Append('_');
            }

            sb.Append(char.ToLowerInvariant(ch));
        }

        return sb.ToString();
    }

    /// <summary>Per document: the counts of the visible bucket, for error analysis.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    internal IReadOnlyList<DocumentRow> DocumentRows { get; init; } = [];

    /// <summary>One row of <c>reports/ingestion-&lt;engine&gt;-documents.jsonl</c>.</summary>
    internal sealed record DocumentRow(
        string Id,
        string Split,
        string Kind,
        string Severity,
        string Class,
        string Family,
        long VisibleTokens,
        long VisibleChars,
        long VisibleCharEdits,
        long BoxHits,
        long InsertedWords,
        long DegradedTokens,
        double Seconds
    );

    /// <summary>Write <c>reports/ingestion-&lt;engine&gt;.json</c>, <c>.md</c> and <c>-documents.jsonl</c> into the dataset.</summary>
    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(
            Path.Combine(dir, $"ingestion-{Engine}-documents.jsonl"),
            Json.ToJsonLines(DocumentRows)
        );
        File.WriteAllBytes(Path.Combine(dir, $"ingestion-{Engine}.json"), Json.ToBytes(this));
        File.WriteAllText(
            Path.Combine(dir, $"ingestion-{Engine}.md"),
            ToMarkdown(),
            new UTF8Encoding(false)
        );
    }

    public string ToMarkdown()
    {
        var inv = CultureInfo.InvariantCulture;
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("F2", CultureInfo.InvariantCulture) : "–";
        var sb = new StringBuilder();
        sb.Append(inv, $"# Ingestion evaluation: {Engine} on {Dataset}\n\n");
        sb.Append(
            inv,
            $"Pipeline `{PipelineVersion}`, splits {string.Join(", ", Splits)}; {Documents} documents, {Pages} pages, "
        );
        sb.Append(
            inv,
            $"{Seconds:F0} s wall clock, {SecondsPerPage:F3} s ingestion per page (one thread).\n\n"
        );
        sb.Append(
            "CER and WER in %; box recall = share of tokens with a one-to-one word of IoU ≥ 0.5; "
        );
        sb.Append("exact = share of tokens whose one-to-one word has the same text. ");
        sb.Append(
            "Visible tokens are the headline; degraded tokens are excluded from it, and decorative rules (`-----`) "
                + "are left out on both sides (DESIGN.md §7.3.8).\n\n"
        );
        sb.Append(
            "| Stratum | Docs | Pages | Visible tokens | CER | WER | Box recall | Exact | Part. clipped CER | Degraded tokens | Degraded CER | Inserted words |\n"
        );
        sb.Append("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|\n");
        foreach (var (key, s) in Strata)
        {
            var v = s.Buckets["visible"];
            var pc = s.Buckets["partially_clipped"];
            var dg = s.Buckets["degraded"];
            sb.Append(
                inv,
                $"| {key} | {s.Documents} | {s.Pages} | {v.Tokens} | {P(v.Cer)} | {P(v.Wer)} | {P(v.BoxRecall)} | {P(v.ExactWordRate)} | {P(pc.Cer)} | {dg.Tokens} | {P(dg.Cer)} | {s.InsertedWords} |\n"
            );
        }

        sb.Append("\n## Page sources (annotated kind → read as)\n\n");
        foreach (var (truth, read) in PageSources)
        {
            sb.Append(
                inv,
                $"- {truth}: {string.Join(", ", read.Select(kv => $"{kv.Key} {kv.Value}"))}\n"
            );
        }

        if (Fields.Count > 0)
        {
            sb.Append("\n## E-invoice fields (documents with XML)\n\n");
            sb.Append(
                "`xml/`: XML-only documents, annotated from the XML (expected 100 %). `hybrid/`: PDFs with "
            );
            sb.Append(
                "embedded XML, annotated from the PDF, which may show other values than the XML.\n\n"
            );
            sb.Append("| Field | Count | Correct | Accuracy |\n|---|---:|---:|---:|\n");
            foreach (var (path, f) in Fields)
            {
                sb.Append(inv, $"| {path} | {f.Count} | {f.Correct} | {P(f.Accuracy)} |\n");
            }
        }

        sb.Append(inv, $"\n## Problems ({ProblemCount})\n\n");
        foreach (var p in Problems.Take(30))
        {
            sb.Append(inv, $"- {p}\n");
        }

        return sb.ToString();
    }
}

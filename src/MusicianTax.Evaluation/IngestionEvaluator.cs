using System.Collections.Concurrent;
using System.Diagnostics;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>Words of one page from an external engine.</summary>
public sealed record ExternalPage(int Page, IReadOnlyList<PredictedWord> Words);

/// <summary>
/// <c>&lt;predictions&gt;/&lt;doc_id&gt;.json</c>: what an external engine (e.g. Tesseract, run
/// from <c>dev/</c>) found on the pages that need OCR.
/// </summary>
public sealed record ExternalPrediction(
    string DocumentId,
    string Engine,
    IReadOnlyList<ExternalPage> Pages
);

/// <summary>What to evaluate.</summary>
public sealed record EvaluationRequest
{
    public required string DatasetDir { get; init; }

    /// <summary>Splits to evaluate; empty means all.</summary>
    public IReadOnlyList<string> Splits { get; init; } = [];

    /// <summary>A short label for the report file name (<c>paddle</c>, <c>tesseract</c>, <c>text</c>).</summary>
    public required string Engine { get; init; }

    public required IngestionOptions Options { get; init; }

    /// <summary>External predictions for pages without a text layer, instead of the OCR of <see cref="Options"/>.</summary>
    public string? PredictionsDir { get; init; }

    /// <summary>
    /// Write the OCR words of every document here, in the format of <see cref="PredictionsDir"/>,
    /// so the run can be scored again without running OCR.
    /// </summary>
    public string? SavePredictionsDir { get; init; }

    public int? Threads { get; init; }

    /// <summary>Document kinds to evaluate; empty means all.</summary>
    public IReadOnlyList<DocumentKind> Kinds { get; init; } = [];

    /// <summary>Evaluate at most this many documents (the first by ID), for quick checks.</summary>
    public int? Limit { get; init; }
}

/// <summary>The result of one document.</summary>
internal sealed record DocumentResult(
    DocumentRecord Doc,
    PageCounts Counts,
    int Pages,
    IReadOnlyList<FieldOutcome> Fields,
    IReadOnlyList<(PageKind Truth, TextSource Read)> PageSources,
    double Seconds,
    IReadOnlyList<string> Problems
);

/// <summary>
/// Runs ingestion over a synthetic dataset and scores it against the annotations
/// (DESIGN.md §7.3.8, EVALUATION.md).
/// </summary>
public static class IngestionEvaluator
{
    public static EvaluationReport Run(EvaluationRequest request, Action<string>? progress = null)
    {
        var docs = Json.ReadJsonLines<DocumentRecord>(
                Path.Combine(request.DatasetDir, "documents.jsonl")
            )
            .Where(d => request.Splits.Count == 0 || request.Splits.Contains(d.Split))
            .Where(d => request.Kinds.Count == 0 || request.Kinds.Contains(d.Kind))
            .OrderBy(d => d.Id, StringComparer.Ordinal)
            .ToList();
        if (request.Limit is { } limit)
        {
            docs = [.. docs.Take(limit)];
        }

        var results = new ConcurrentBag<DocumentResult>();
        var done = 0;
        var clock = Stopwatch.StartNew();
        Parallel.ForEach(
            docs,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = request.Threads ?? Environment.ProcessorCount,
            },
            doc =>
            {
                results.Add(EvaluateDocument(request, doc));
                var n = Interlocked.Increment(ref done);
                if (n % 10 == 0 || n == docs.Count)
                {
                    progress?.Invoke(
                        $"{n}/{docs.Count} documents, {clock.Elapsed.TotalSeconds:F0} s"
                    );
                }
            }
        );

        var name = Json.Read<DatasetManifest>(
            Path.Combine(request.DatasetDir, "dataset.json")
        ).Name;
        return EvaluationReport.Build(
            name,
            request,
            [.. results.OrderBy(r => r.Doc.Id, StringComparer.Ordinal)],
            clock.Elapsed.TotalSeconds
        );
    }

    private static DocumentResult EvaluateDocument(EvaluationRequest request, DocumentRecord doc)
    {
        var annotation = Json.Read<DocumentAnnotation>(
            Path.Combine(request.DatasetDir, "annotations", doc.Id + ".json")
        );
        var problems = new List<string>();
        var clock = Stopwatch.StartNew();
        IngestedDocument? ingested = null;
        try
        {
            // No time limit: it would make the scores depend on machine load.
            var options = request.Options with
            {
                Limits = request.Options.Limits with { PageTimeout = TimeSpan.MaxValue },
            };
            ingested = Ingestor.Ingest(
                File.ReadAllBytes(Path.Combine(request.DatasetDir, doc.File)),
                options
            );
            problems.AddRange(
                ingested
                    .Problems.Where(p =>
                        request.PredictionsDir is null
                        || !p.Contains("OCR was not run", StringComparison.Ordinal)
                    )
                    .Select(p => $"{doc.Id}: {p}")
            );
        }
        catch (IngestionException e)
        {
            problems.Add($"{doc.Id}: {e.Message}");
        }

        var seconds = clock.Elapsed.TotalSeconds;
        ExternalPrediction? external = null;
        if (request.PredictionsDir is { } dir && File.Exists(Path.Combine(dir, doc.Id + ".json")))
        {
            external = Json.Read<ExternalPrediction>(Path.Combine(dir, doc.Id + ".json"));
        }

        if (request.SavePredictionsDir is { } save && ingested is not null)
        {
            var ocrPages = ingested
                .Pages.Where(p => p.Source == TextSource.Ocr)
                .Select(p => new ExternalPage(
                    p.Index,
                    [
                        .. ingested
                            .Words.Where(w => w.Page == p.Index)
                            .Select(w => new PredictedWord(w.Text, w.Box, w.Confidence)),
                    ]
                ))
                .ToList();
            if (ocrPages.Count > 0)
            {
                Directory.CreateDirectory(save);
                File.WriteAllBytes(
                    Path.Combine(save, doc.Id + ".json"),
                    Json.ToBytes(
                        new ExternalPrediction(doc.Id, request.Engine, ocrPages),
                        indented: false
                    )
                );
            }
        }

        var counts = new PageCounts();
        var sources = new List<(PageKind, TextSource)>();
        foreach (var page in annotation.Pages)
        {
            var read = ingested?.Pages.FirstOrDefault(p => p.Index == page.Index);
            var source = read?.Source ?? TextSource.None;
            IReadOnlyList<PredictedWord> words = [];
            if (source != TextSource.None)
            {
                words =
                [
                    .. ingested!
                        .Words.Where(w => w.Page == page.Index)
                        .Select(w => new PredictedWord(w.Text, w.Box, w.Confidence)),
                ];
            }
            else if (external?.Pages.FirstOrDefault(p => p.Page == page.Index) is { } ep)
            {
                words = ep.Words;
                source = TextSource.Ocr;
            }

            sources.Add((page.Kind, source));
            counts.Add(
                PageMatcher.Score([.. annotation.Tokens.Where(t => t.Page == page.Index)], words)
            );
        }

        IReadOnlyList<FieldOutcome> fields = [];
        if (doc.XmlFile is not null)
        {
            if (ingested?.EInvoice is { } invoice)
            {
                fields = FieldComparer.Compare(annotation.Fields, invoice.Fields);
            }
            else
            {
                problems.Add($"{doc.Id}: no e-invoice found");
                fields = FieldComparer.Compare(annotation.Fields, Empty);
            }
        }

        return new DocumentResult(
            doc,
            counts,
            annotation.Pages.Count,
            fields,
            sources,
            seconds,
            problems
        );
    }

    private static readonly DocumentFields Empty = new()
    {
        DocumentNumber = FieldValue<string>.AbsentValue,
        DocumentDate = FieldValue<DateOnly>.AbsentValue,
        ServicePeriodStart = FieldValue<DateOnly>.AbsentValue,
        ServicePeriodEnd = FieldValue<DateOnly>.AbsentValue,
        DueDate = FieldValue<DateOnly>.AbsentValue,
        IssuerName = FieldValue<string>.AbsentValue,
        IssuerVatId = FieldValue<string>.AbsentValue,
        IssuerTaxNumber = FieldValue<string>.AbsentValue,
        IssuerIban = FieldValue<string>.AbsentValue,
        RecipientName = FieldValue<string>.AbsentValue,
        Currency = FieldValue<string>.AbsentValue,
        NetTotal = FieldValue<Money>.AbsentValue,
        VatTotal = FieldValue<Money>.AbsentValue,
        GrossTotal = FieldValue<Money>.AbsentValue,
        PrintedVatTreatment = FieldValue<string>.AbsentValue,
        PaymentReference = FieldValue<string>.AbsentValue,
        LineItems = [],
        VatBreakdown = [],
        AccountIban = FieldValue<string>.AbsentValue,
        OpeningBalance = FieldValue<Money>.AbsentValue,
        ClosingBalance = FieldValue<Money>.AbsentValue,
        StatementLines = [],
    };
}

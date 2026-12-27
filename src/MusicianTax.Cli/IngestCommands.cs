using MusicianTax.Dataset;
using MusicianTax.Ingestion;
using MusicianTax.Ingestion.Ocr;
using MusicianTax.Schema;

namespace MusicianTax.Cli;

/// <summary>One row of <c>index.jsonl</c> written by <c>mtax ingest pages</c>.</summary>
internal sealed record PageImageRecord(
    string DocumentId,
    int Page,
    string File,
    int WidthPx,
    int HeightPx,
    double Dpi
);

/// <summary>The <c>mtax ingest</c> commands (DESIGN.md §7.3.9).</summary>
internal static class IngestCommands
{
    public static int File(Args a)
    {
        var path = a.Positional(0);
        var options = Options(a);
        var result = Ingestor.Ingest(System.IO.File.ReadAllBytes(path), options);
        var json = Json.ToBytes(result);
        if (a.Optional("--out") is { } outPath)
        {
            AtomicFile.Write(outPath, json);
            Console.WriteLine(
                $"{result.Pages.Count} pages, {result.Words.Count} words{(result.EInvoice is null ? "" : ", e-invoice")}, {result.Problems.Count} problems → {outPath}"
            );
        }
        else
        {
            using var stdout = Console.OpenStandardOutput();
            stdout.Write(json);
        }

        return 0;
    }

    public static int Eval(Args a)
    {
        var dir = a.Positional(0);
        var predictions = a.Optional("--predictions");
        var engine = a.Optional("--engine") ?? (predictions is null ? "paddle" : "external");
        var options =
            engine == "text" || predictions is not null ? new IngestionOptions() : Options(a);
        var request = new Evaluation.EvaluationRequest
        {
            DatasetDir = dir,
            Splits = a.Optional("--split") is { } s
                ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : [],
            Engine = engine,
            Options = options,
            PredictionsDir = predictions,
            SavePredictionsDir = a.Optional("--save-predictions"),
            Threads = a.Optional("--threads") is { } t
                ? int.Parse(t, System.Globalization.CultureInfo.InvariantCulture)
                : null,
            Kinds = a.Optional("--kind") is { } k
                ?
                [
                    .. k.Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => Enum.Parse<DocumentKind>(x, ignoreCase: true)),
                ]
                : [],
            Limit = a.Optional("--limit") is { } l
                ? int.Parse(l, System.Globalization.CultureInfo.InvariantCulture)
                : null,
        };
        var report = Evaluation.IngestionEvaluator.Run(request, msg =>
        {
            lock (Console.Error)
            {
                Console.Error.Write("\r" + msg + "   ");
            }
        });
        Console.Error.WriteLine();
        report.Write(dir);
        var all = report.Strata["all"].Buckets["visible"];
        Console.WriteLine(
            $"{report.Documents} documents, {report.Pages} pages: visible CER {100 * (all.Cer ?? 0):F2} %, WER {100 * (all.Wer ?? 0):F2} %, box recall {100 * (all.BoxRecall ?? 0):F2} % → {Path.Combine(dir, "reports", $"ingestion-{engine}.md")}"
        );
        return 0;
    }

    /// <summary>
    /// Ingest every document of a dataset into <c>&lt;out&gt;/&lt;doc_id&gt;.json</c> (an
    /// <see cref="IngestedDocument"/>), so later phases can read the text without running OCR
    /// again. Existing files of the same pipeline version are kept (resumable); there is no time
    /// limit, so the output does not depend on machine load.
    /// </summary>
    public static int Batch(Args a)
    {
        var dir = a.Positional(0);
        var outDir = a.Required("--out");
        var splits = a.Optional("--split") is { } s
            ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
            : [];
        var options = Options(a);
        options = options with { Limits = options.Limits with { PageTimeout = TimeSpan.MaxValue } };
        var pipeline = Ingestor.PipelineVersion(options);
        var docs = Json.ReadJsonLines<DocumentRecord>(Path.Combine(dir, "documents.jsonl"))
            .Where(d => splits.Length == 0 || splits.Contains(d.Split))
            .OrderBy(d => d.Id, StringComparer.Ordinal)
            .ToList();
        Directory.CreateDirectory(outDir);
        var done = 0;
        var failed = new System.Collections.Concurrent.ConcurrentBag<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Parallel.ForEach(
            docs,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = a.Optional("--threads") is { } t
                    ? Int(t)
                    : Environment.ProcessorCount,
            },
            doc =>
            {
                var target = Path.Combine(outDir, doc.Id + ".json");
                if (!IsCurrent(target, pipeline))
                {
                    try
                    {
                        var result = Ingestor.Ingest(
                            System.IO.File.ReadAllBytes(Path.Combine(dir, doc.File)),
                            options
                        );
                        AtomicFile.Write(target, Json.ToBytes(result, indented: false));
                    }
                    catch (IngestionException e)
                    {
                        failed.Add($"{doc.Id}: {e.Message}");
                    }
                }

                var n = Interlocked.Increment(ref done);
                if (n % 10 == 0 || n == docs.Count)
                {
                    lock (Console.Error)
                    {
                        Console.Error.Write(
                            $"\r{n}/{docs.Count} documents, {clock.Elapsed.TotalSeconds:F0} s   "
                        );
                    }
                }
            }
        );
        Console.Error.WriteLine();
        foreach (var f in failed.Order(StringComparer.Ordinal))
        {
            Console.WriteLine(f);
        }

        Console.WriteLine(
            $"{docs.Count - failed.Count} of {docs.Count} documents ingested ({pipeline}) → {outDir}"
        );
        return failed.IsEmpty ? 0 : 1;
    }

    private static bool IsCurrent(string path, string pipeline)
    {
        if (!System.IO.File.Exists(path))
        {
            return false;
        }

        try
        {
            return Json.Read<IngestedDocument>(path).PipelineVersion == pipeline;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Export the pages that need OCR as PNG, with <c>index.jsonl</c>, for external engines
    /// (dev/ocr_benchmark/run_tesseract.py).
    /// </summary>
    public static int Pages(Args a)
    {
        var dir = a.Positional(0);
        var outDir = a.Required("--out");
        var splits = a.Optional("--split") is { } s
            ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
            : [];
        var options = new IngestionOptions();
        if (a.Optional("--dpi") is { } dpi)
        {
            options = options with { OcrDpi = Int(dpi) };
        }

        var docs = Json.ReadJsonLines<DocumentRecord>(Path.Combine(dir, "documents.jsonl"))
            .Where(d =>
                d.File.EndsWith(".pdf", StringComparison.Ordinal)
                && d.Kind is DocumentKind.Raster or DocumentKind.Mixed
            )
            .Where(d => splits.Length == 0 || splits.Contains(d.Split))
            .OrderBy(d => d.Id, StringComparer.Ordinal)
            .ToList();
        var rows = new System.Collections.Concurrent.ConcurrentBag<PageImageRecord>();
        Parallel.ForEach(docs, doc =>
        {
            foreach (
                var (page, image, d) in Ingestor.PagesForOcr(
                    System.IO.File.ReadAllBytes(Path.Combine(dir, doc.File)),
                    options
                )
            )
            {
                var file = $"{doc.Id}/p{page:000}.png";
                AtomicFile.Write(Path.Combine(outDir, file), image.EncodePng());
                rows.Add(
                    new PageImageRecord(
                        doc.Id,
                        page,
                        file,
                        image.Width,
                        image.Height,
                        Math.Round(d, 3)
                    )
                );
            }
        });
        var ordered = rows.OrderBy(r => r.DocumentId, StringComparer.Ordinal)
            .ThenBy(r => r.Page)
            .ToList();
        AtomicFile.Write(Path.Combine(outDir, "index.jsonl"), Json.ToJsonLines(ordered));
        Console.WriteLine($"{ordered.Count} pages of {docs.Count} documents → {outDir}");
        return 0;
    }

    /// <summary>Ingestion options from the command line; OCR uses <c>--models</c> (default: models/ppocr-v5-latin).</summary>
    internal static IngestionOptions Options(Args a)
    {
        if (a.Flag("--no-ocr"))
        {
            return new IngestionOptions();
        }

        var models = a.Optional("--models")
            ?? Path.Combine(Program.FindRoot(), "models", "ppocr-v5-latin");
        var settings = new PaddleOcrSettings();
        if (a.Optional("--det-max-side") is { } d)
        {
            settings = settings with { DetMaxSide = Int(d) };
        }

        if (a.Optional("--word-height") is { } wh)
        {
            settings = settings with { WordHeightFactor = Dbl(wh) };
        }

        if (a.Optional("--unclip") is { } u)
        {
            settings = settings with { UnclipRatio = Dbl(u) };
        }

        if (a.Optional("--box-threshold") is { } bt)
        {
            settings = settings with { BoxThreshold = Dbl(bt) };
        }

        var options = new IngestionOptions { Ocr = PaddleOcrEngine.Load(models, settings) };
        if (a.Optional("--dpi") is { } dpi)
        {
            options = options with { OcrDpi = Int(dpi) };
        }

        return options;
    }

    private static int Int(string s) =>
        int.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    private static double Dbl(string s) =>
        double.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
}

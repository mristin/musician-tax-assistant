using System.Globalization;
using MusicianTax.Classification;
using MusicianTax.Constraints;
using MusicianTax.Dataset;
using MusicianTax.Extraction;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax check</c> commands (DESIGN.md §7.6.5).</summary>
internal static class CheckCommands
{
    private static string Models(Args a, string option, string name) =>
        a.Optional(option) ?? Path.Combine(Program.FindRoot(), "models", name);

    public static int File(Args a)
    {
        var path = a.Positional(0);
        var doc = path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? Json.Read<IngestedDocument>(path)
            : Ingestor.Ingest(System.IO.File.ReadAllBytes(path), IngestCommands.Options(a));
        var profile = a.Optional("--profile") is { } p ? Json.Read<UserProfile>(p) : null;
        using var classifierModel = ClassifierModel.Load(
            Models(a, "--classifier", "doc-classifier"),
            useFusion: true
        );
        var classified = new DocumentClassifier(classifierModel).Classify(doc, profile);
        var cls = ExtractionExport.ClosedClass(classified);
        using var model = ExtractorModel.Load(Models(a, "--model", "field-extractor"));
        var report = ConstraintChecker.Check(
            new DocumentExtractor(model).Extract(
                doc,
                cls,
                profile,
                subtype: classified.Subtype.Value
            )
        );
        var json = Json.ToBytes(report);
        if (a.Optional("--out") is { } outPath)
        {
            AtomicFile.Write(outPath, json);
            Console.WriteLine(
                $"{report.Checks.Count(c => c.Status == CheckStatus.Satisfied)} satisfied, {report.Checks.Count(c => c.Status == CheckStatus.Violated)} violated, {report.Decisions.Count} decisions → {outPath}"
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
        var request = new Evaluation.ConstraintRequest
        {
            DatasetDir = dir,
            IngestedDir = a.Required("--ingested"),
            ClassifierDir = Models(a, "--classifier", "doc-classifier"),
            ExtractorDir = Models(a, "--model", "field-extractor"),
            Splits = a.Optional("--split") is { } s
                ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : [],
            Label = a.Optional("--label") ?? "model",
            Threads = a.Optional("--threads") is { } t
                ? int.Parse(t, CultureInfo.InvariantCulture)
                : null,
        };
        var r = Evaluation.ConstraintEvaluator.Run(request, msg =>
        {
            lock (Console.Error)
            {
                Console.Error.Write("\r" + msg + "   ");
            }
        });
        Console.Error.WriteLine();
        r.Write(dir);
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("F2", CultureInfo.InvariantCulture) : "–";
        Console.WriteLine(
            $"values before  P {P(r.Before.Precision)}  R {P(r.Before.Recall)}  F1 {P(r.Before.F1)}"
        );
        Console.WriteLine(
            $"values after   P {P(r.After.Precision)}  R {P(r.After.Recall)}  F1 {P(r.After.F1)}"
        );
        Console.WriteLine($"decisions {r.Decisions} ({r.DecisionsCorrect} correct)");
        Console.WriteLine(
            $"conflicts: precision {P(r.Conflicts.Precision)}, recall {P(r.Conflicts.Recall)}; false: {r.FalseConflictsFromExtraction} extraction, {r.FalseConflictsOnTruth} on annotations"
        );
        Console.WriteLine($"→ {Path.Combine(dir, "reports", $"constraints-{request.Label}.md")}");
        return 0;
    }
}

using System.Globalization;
using MusicianTax.Dataset;
using MusicianTax.Evaluation;
using MusicianTax.Reconciliation;
using MusicianTax.Schema;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax reconcile</c> commands (DESIGN.md §7.8.5).</summary>
internal static class ReconcileCommands
{
    private static string Models(Args a, string option, string name) =>
        a.Optional(option) ?? Path.Combine(Program.ModelsDir(), name);

    private static void Progress(string msg)
    {
        lock (Console.Error)
        {
            Console.Error.Write("\r" + msg + "   ");
        }
    }

    /// <summary>Fits the pair models on the annotation's fields of the train split.</summary>
    public static int Train(Args a)
    {
        var dir = a.Positional(0);
        var thresholds = (a.Optional("--thresholds") ?? "0,0,0")
            .Split(',')
            .Select(t => double.Parse(t, CultureInfo.InvariantCulture))
            .ToArray();
        var worlds = ReconciliationEvaluator.Load(
            new ReconciliationRequest
            {
                DatasetDir = dir,
                Splits = [a.Optional("--split") ?? "train"],
                ExcludeFamilies = (a.Optional("--exclude-family") ?? "")
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .ToHashSet(StringComparer.Ordinal),
            },
            Progress
        );
        Console.Error.WriteLine();
        var name = Json.Read<DatasetManifest>(Path.Combine(dir, "dataset.json")).Name;
        var model = ReconciliationEvaluator.Fit(
            name,
            worlds,
            thresholds[0],
            thresholds[1],
            thresholds[2]
        );
        var outDir = a.Required("--out");
        Directory.CreateDirectory(outDir);
        AtomicFile.Write(Path.Combine(outDir, "model.json"), Json.ToBytes(model));
        Console.WriteLine(
            $"{model.ModelVersion}: {model.Evidence.Matches}/{model.Evidence.NonMatches} evidence pairs, {model.Lines.Matches}/{model.Lines.NonMatches} line pairs, {model.Payment.Matches}/{model.Payment.NonMatches} payment pairs (match/non-match) → {outDir}"
        );
        return 0;
    }

    public static int Eval(Args a)
    {
        var dir = a.Positional(0);
        var model = Json.Read<ReconcilerModel>(
            Path.Combine(Models(a, "--model", "reconciler"), "model.json")
        );
        var splits = a.Optional("--split") is { } s
            ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
            : [];
        var ingested = a.Optional("--ingested");
        var request = new ReconciliationRequest
        {
            DatasetDir = dir,
            Splits = splits,
            IngestedDir = ingested,
            ClassifierDir = Models(a, "--classifier", "doc-classifier"),
            ExtractorDir = Models(a, "--extractor", "field-extractor"),
            Threads = a.Optional("--threads") is { } t
                ? int.Parse(t, CultureInfo.InvariantCulture)
                : null,
            WorldsWithFamily = a.Optional("--worlds-with-family"),
            WithoutReferences = a.Flag("--without-references"),
        };
        var worlds = ReconciliationEvaluator.Load(request, Progress);
        Console.Error.WriteLine();
        var label = a.Optional("--label") ?? "model";
        var r = ReconciliationEvaluator.Evaluate(
            model,
            worlds,
            Json.Read<DatasetManifest>(Path.Combine(dir, "dataset.json")).Name,
            label,
            ingested is null ? "annotations" : "the shipped classifier and extractor",
            [.. worlds.Count == 0 ? [] : splits]
        );
        r.Write(dir);
        if (a.Optional("--details") is { } details)
        {
            AtomicFile.Write(
                details,
                Json.ToJsonLines(ReconciliationEvaluator.Details(model, worlds))
            );
        }
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("F2", CultureInfo.InvariantCulture) : "–";
        Console.WriteLine(
            $"evidence grouping  P {P(r.Grouping.Precision)}  R {P(r.Grouping.Recall)}  F1 {P(r.Grouping.F1)}"
        );
        Console.WriteLine(
            $"line duplicates    P {P(r.LineDuplicates.Precision)}  R {P(r.LineDuplicates.Recall)}  F1 {P(r.LineDuplicates.F1)}"
        );
        Console.WriteLine(
            $"payments           P {P(r.Payments.Precision)}  R {P(r.Payments.Recall)}  F1 {P(r.Payments.F1)}"
        );
        Console.WriteLine($"double counted     {r.DoubleCounted} of {r.Transactions} transactions");
        Console.WriteLine($"→ {Path.Combine(dir, "reports", $"reconciliation-{label}.md")}");
        return 0;
    }
}

using System.Globalization;
using MusicianTax.Dataset;
using MusicianTax.Evaluation;
using MusicianTax.Schema;
using MusicianTax.Uncertainty;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax calibrate</c> commands (DESIGN.md §7.9.5).</summary>
internal static class CalibrateCommands
{
    private static string Models(Args a, string option, string name) =>
        a.Optional(option) ?? Path.Combine(Program.FindRoot(), "models", name);

    private static void Progress(string msg)
    {
        lock (Console.Error)
        {
            Console.Error.Write("\r" + msg + "   ");
        }
    }

    private static UncertaintyRequest Request(Args a, string dir, IReadOnlyList<string> splits) =>
        new()
        {
            DatasetDir = dir,
            IngestedDir = a.Required("--ingested"),
            ClassifierDir = Models(a, "--classifier", "doc-classifier"),
            ExtractorDir = Models(a, "--extractor", "field-extractor"),
            Splits = splits,
            Threads = a.Optional("--threads") is { } t
                ? int.Parse(t, CultureInfo.InvariantCulture)
                : null,
        };

    /// <summary>Fits conformal sets, field calibration and the accept threshold on the calibration split.</summary>
    public static int Fit(Args a)
    {
        var dir = a.Positional(0);
        var (items, cv, ev) = UncertaintyEvaluator.Collect(
            Request(a, dir, ["calibration"]),
            Progress
        );
        Console.Error.WriteLine();
        var name = Json.Read<DatasetManifest>(Path.Combine(dir, "dataset.json")).Name;
        var model = UncertaintyEvaluator.Fit(name, cv, ev, items);
        var outDir = a.Optional("--out")
            ?? Path.Combine(Program.FindRoot(), "models", "calibration");
        Directory.CreateDirectory(outDir);
        AtomicFile.Write(Path.Combine(outDir, "model.json"), Json.ToBytes(model));
        Console.WriteLine(
            $"{model.CalibrationDocuments} documents, {model.CalibrationValues} values; accept ≥ {model.AcceptThreshold.ToString("0.000", CultureInfo.InvariantCulture)} → {outDir}"
        );
        return 0;
    }

    public static int Eval(Args a)
    {
        var dir = a.Positional(0);
        var model = Json.Read<CalibrationModel>(
            Path.Combine(Models(a, "--model", "calibration"), "model.json")
        );
        var splits = a.Optional("--split") is { } s
            ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
            : [];
        var (items, cv, ev) = UncertaintyEvaluator.Collect(Request(a, dir, splits), Progress);
        Console.Error.WriteLine();
        if (cv != model.ClassifierVersion || ev != model.ExtractorVersion)
        {
            throw new UsageException(
                $"The calibration belongs to {model.ClassifierVersion} and {model.ExtractorVersion}, not {cv} and {ev}."
            );
        }

        var label = a.Optional("--label") ?? "model";
        var r = UncertaintyEvaluator.Evaluate(
            model,
            items,
            Json.Read<DatasetManifest>(Path.Combine(dir, "dataset.json")).Name,
            label,
            splits
        );
        r.Write(dir);
        Console.Write(r.ToMarkdown());
        return 0;
    }
}

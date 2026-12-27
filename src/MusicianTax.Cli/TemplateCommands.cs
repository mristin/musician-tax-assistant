using System.Globalization;
using MusicianTax.Schema;
using MusicianTax.Templates;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax template</c> commands (DESIGN.md §7.7.5).</summary>
internal static class TemplateCommands
{
    private static string Models(Args a, string option, string name) =>
        a.Optional(option) ?? Path.Combine(Program.FindRoot(), "models", name);

    public static int Fingerprint(Args a)
    {
        var doc = Json.Read<IngestedDocument>(a.Positional(0));
        Console.WriteLine(Fingerprints.Of(doc).Encode());
        return 0;
    }

    public static int Eval(Args a)
    {
        var dir = a.Positional(0);
        var request = new Evaluation.TemplateRequest
        {
            DatasetDir = dir,
            IngestedDir = a.Required("--ingested"),
            ClassifierDir = Models(a, "--classifier", "doc-classifier"),
            ExtractorDir = Models(a, "--model", "field-extractor"),
            Splits = a.Optional("--split") is { } s
                ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : [],
            Label = a.Optional("--label") ?? "model",
            Threshold = a.Optional("--threshold") is { } th
                ? double.Parse(th, CultureInfo.InvariantCulture)
                : null,
            Threads = a.Optional("--threads") is { } n
                ? int.Parse(n, CultureInfo.InvariantCulture)
                : null,
        };
        var r = Evaluation.TemplateEvaluator.Run(request, msg =>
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
        var c = r.Clustering.First(x => Math.Abs(x.Threshold - r.Threshold) < 1e-9);
        Console.WriteLine(
            $"clustering at {r.Threshold.ToString("0.00", CultureInfo.InvariantCulture)}: B³ P {P(c.Precision)} R {P(c.Recall)} F1 {P(c.F1)}, {c.Clusters} clusters for {r.Issuers} issuers"
        );
        foreach (var t in r.Transfer)
        {
            Console.WriteLine(
                $"{t.Policy}: {t.Documents} documents, header F1 {P(t.Model.F1)} → {P(t.WithTemplate.F1)} ({t.Fixed} fixed, {t.Broken} broken)"
            );
        }

        Console.WriteLine($"→ {Path.Combine(dir, "reports", $"templates-{request.Label}.md")}");
        return 0;
    }
}

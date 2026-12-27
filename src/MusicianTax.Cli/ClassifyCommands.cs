using System.Globalization;
using MusicianTax.Classification;
using MusicianTax.Dataset;
using MusicianTax.Features;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax classify</c> commands (DESIGN.md §7.4.9).</summary>
internal static class ClassifyCommands
{
    private static string ModelDir(Args a) =>
        a.Optional("--model") ?? Path.Combine(Program.FindRoot(), "models", "doc-classifier");

    public static int File(Args a)
    {
        var path = a.Positional(0);
        var bytes = System.IO.File.ReadAllBytes(path);
        IngestedDocument doc;
        if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            doc = Json.Read<IngestedDocument>(path);
        }
        else
        {
            doc = Ingestor.Ingest(bytes, IngestCommands.Options(a));
        }

        var profile = a.Optional("--profile") is { } p ? Json.Read<UserProfile>(p) : null;
        using var model = ClassifierModel.Load(ModelDir(a), useFusion: !a.Flag("--linear"));
        var result = new DocumentClassifier(model).Classify(doc, profile);
        var json = Json.ToBytes(result);
        if (a.Optional("--out") is { } outPath)
        {
            AtomicFile.Write(outPath, json);
            Console.WriteLine(
                $"{result.Class} / {result.Subtype.Value} / {result.Direction.Value} / {result.Purpose?.Value ?? "–"}; review: {string.Join(", ", result.Review)} → {outPath}"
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
        var linear = a.Flag("--linear");
        var request = new Evaluation.ClassificationRequest
        {
            DatasetDir = dir,
            IngestedDir = a.Required("--ingested"),
            ModelDir = ModelDir(a),
            Splits = a.Optional("--split") is { } s
                ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : [],
            LinearOnly = linear,
            SkipMissing = a.Flag("--skip-missing"),
            Label = a.Optional("--label") ?? (linear ? "linear" : "model"),
            Threads = a.Optional("--threads") is { } t
                ? int.Parse(t, CultureInfo.InvariantCulture)
                : null,
        };
        var report = Evaluation.ClassificationEvaluator.Run(request, msg =>
        {
            lock (Console.Error)
            {
                Console.Error.Write("\r" + msg + "   ");
            }
        });
        Console.Error.WriteLine();
        report.Write(dir);
        foreach (var (head, strata) in report.Heads)
        {
            var m = strata["all"];
            Console.WriteLine(
                $"{head, -22} {m.Documents, 5} documents  accuracy {100 * (m.Accuracy ?? 0), 6:F2} %  macro-F1 {100 * (m.MacroF1 ?? 0), 6:F2} %"
            );
        }

        var o = report.OutOfScope;
        Console.WriteLine(
            $"out of scope: in-scope accepted {100 * (o.InScopeAccepted ?? 0):F2} %, unknown recall {(o.UnknownRecall is { } r ? (100 * r).ToString("F2", CultureInfo.InvariantCulture) + " %" : "–")}, AUROC {(o.Auroc is { } u ? (100 * u).ToString("F2", CultureInfo.InvariantCulture) + " %" : "–")}"
        );
        Console.WriteLine(
            $"→ {Path.Combine(dir, "reports", $"classification-{request.Label}.md")}"
        );
        return 0;
    }

    /// <summary>
    /// Equivalence test (DESIGN.md §7.1): recompute in C# the scores the training script
    /// computed in Python for the exported features of one split.
    /// Columns: linear heads (<see cref="DocumentClassifier.HeadOrder"/>), out-of-scope
    /// similarity, then the fusion heads in the same order.
    /// </summary>
    public static int Check(Args a)
    {
        var features = a.Required("--features");
        var split = a.Optional("--split") ?? "validation";
        var (expected, shape) = Npy.ReadFloat(a.Required("--expected"));
        using var model = ClassifierModel.Load(ModelDir(a));
        var dir = Path.Combine(features, split);
        var data = Npy.ReadFloat(Path.Combine(dir, "text_data.npy")).Data;
        var indices = Npy.ReadInt32(
            System.IO.File.ReadAllBytes(Path.Combine(dir, "text_indices.npy"))
        );
        var indptr = Npy.ReadInt64(
            System.IO.File.ReadAllBytes(Path.Combine(dir, "text_indptr.npy"))
        );
        var (dense, denseShape) = Npy.ReadFloat(Path.Combine(dir, "dense.npy"));
        var n = indptr.Length - 1;
        if (shape[0] != n)
        {
            Console.Error.WriteLine($"Expected {shape[0]} rows, the split has {n}.");
            return 1;
        }

        var cols = shape[1];
        double worst = 0;
        var failures = 0;
        for (var i = 0; i < n; i++)
        {
            var from = (int)indptr[i];
            var to = (int)indptr[i + 1];
            var x = new SparseVector(indices[from..to], data[from..to], model.Dimension);
            var linear = DocumentClassifier.HeadOrder.ToDictionary(
                h => h,
                h => model.Heads[h].Scores(x),
                StringComparer.Ordinal
            );
            var row = new List<double>();
            foreach (var h in DocumentClassifier.HeadOrder)
            {
                row.AddRange(linear[h]);
            }

            row.Add(model.Neighbours.Similarity(x, model.Dimension));
            if (model.Fusion is { } fusion)
            {
                var input = DocumentClassifier.FusionInput(
                    linear,
                    dense[(i * denseShape[1])..((i + 1) * denseShape[1])]
                );
                foreach (var h in DocumentClassifier.HeadOrder.Where(fusion.Has))
                {
                    row.AddRange(fusion.Scores(h, input));
                }
            }

            if (row.Count != cols)
            {
                Console.Error.WriteLine($"Expected {cols} columns, C# computes {row.Count}.");
                return 1;
            }

            for (var c = 0; c < cols; c++)
            {
                var e = expected[(i * cols) + c];
                var diff = Math.Abs(row[c] - e);
                worst = Math.Max(worst, diff);
                if (diff > 1e-4 + (1e-4 * Math.Abs(e)))
                {
                    failures++;
                }
            }
        }

        Console.WriteLine(
            $"Equivalence: {n} documents × {cols} scores, largest difference {worst:G3}, {failures} beyond tolerance."
        );
        return failures == 0 ? 0 : 1;
    }
}

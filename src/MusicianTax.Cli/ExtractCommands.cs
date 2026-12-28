using System.Globalization;
using MusicianTax.Classification;
using MusicianTax.Dataset;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax extract</c> commands (DESIGN.md §7.5.8).</summary>
internal static class ExtractCommands
{
    private static string ModelDir(Args a) =>
        a.Optional("--model") ?? Path.Combine(Program.FindRoot(), "models", "field-extractor");

    private static string ClassifierDir(Args a) =>
        a.Optional("--classifier") ?? Path.Combine(Program.FindRoot(), "models", "doc-classifier");

    public static int Export(Args a)
    {
        var outDir = a.Required("--out");
        var manifest = ExtractionExport.Run(
            a.Positional(0),
            a.Required("--ingested"),
            ClassifierDir(a),
            outDir,
            msg => Console.Error.WriteLine(msg)
        );
        Console.WriteLine(
            $"{manifest.Documents.Values.Sum()} documents, {manifest.NodeNames.Count} node and {manifest.EdgeNames.Count} edge features, {manifest.Tags.Count} tags, {manifest.Missing.Count} without an ingested record → {outDir}"
        );
        return manifest.Missing.Count == 0 ? 0 : 1;
    }

    public static int File(Args a)
    {
        var path = a.Positional(0);
        var doc = path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? Json.Read<IngestedDocument>(path)
            : Ingestor.Ingest(System.IO.File.ReadAllBytes(path), IngestCommands.Options(a));
        var profile = a.Optional("--profile") is { } p ? Json.Read<UserProfile>(p) : null;
        using var classifierModel = ClassifierModel.Load(ClassifierDir(a), useFusion: true);
        var classified = new DocumentClassifier(classifierModel).Classify(doc, profile);
        var cls = ExtractionExport.ClosedClass(classified);
        using var model = a.Flag("--rules") ? null : ExtractorModel.Load(ModelDir(a));
        var result = new DocumentExtractor(model).Extract(
            doc,
            cls,
            profile,
            subtype: classified.Subtype.Value
        );
        var json = Json.ToBytes(result);
        if (a.Optional("--out") is { } outPath)
        {
            AtomicFile.Write(outPath, json);
            Console.WriteLine(
                $"{cls}, {result.Source}; review: {string.Join(", ", result.Review)} → {outPath}"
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
        var rules = a.Flag("--rules");
        var request = new Evaluation.ExtractionRequest
        {
            DatasetDir = dir,
            IngestedDir = a.Required("--ingested"),
            ClassifierDir = ClassifierDir(a),
            ModelDir = rules ? null : ModelDir(a),
            Splits = a.Optional("--split") is { } s
                ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : [],
            SkipMissing = a.Flag("--skip-missing"),
            Label = a.Optional("--label") ?? (rules ? "rules" : "model"),
            Threads = a.Optional("--threads") is { } t
                ? int.Parse(t, CultureInfo.InvariantCulture)
                : null,
        };
        var report = Evaluation.ExtractionEvaluator.Run(request, msg =>
        {
            lock (Console.Error)
            {
                Console.Error.Write("\r" + msg + "   ");
            }
        });
        Console.Error.WriteLine();
        report.Write(dir);
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("F2", CultureInfo.InvariantCulture) : "–";
        Console.WriteLine(
            $"all values   P {P(report.Headline.Precision)}  R {P(report.Headline.Recall)}  F1 {P(report.Headline.F1)} [{P(report.Headline.F1Interval?[0])}, {P(report.Headline.F1Interval?[1])}]"
        );
        Console.WriteLine(
            $"header       P {P(report.HeaderFields.Precision)}  R {P(report.HeaderFields.Recall)}  F1 {P(report.HeaderFields.F1)}"
        );
        Console.WriteLine(
            $"table cells  P {P(report.TableCells.Precision)}  R {P(report.TableCells.Recall)}  F1 {P(report.TableCells.F1)}"
        );
        Console.WriteLine($"→ {Path.Combine(dir, "reports", $"extraction-{request.Label}.md")}");
        return 0;
    }

    /// <summary>
    /// Equivalence test (DESIGN.md §7.1): the C# ONNX outputs for the exported graphs of
    /// one split against the training script's outputs (node probabilities, and edge
    /// probabilities for the graph network).
    /// </summary>
    public static int Check(Args a)
    {
        var dir = Path.Combine(a.Required("--features"), a.Optional("--split") ?? "validation");
        var (expected, shape) = Npy.ReadFloat(a.Required("--expected"));
        var expectedEdges = a.Optional("--expected-edges") is { } ee
            ? Npy.ReadFloat(ee).Data
            : null;
        using var model = ExtractorModel.Load(ModelDir(a));
        var (dense, denseShape) = Npy.ReadFloat(Path.Combine(dir, "node_dense.npy"));
        var words = Npy.ReadInt64(System.IO.File.ReadAllBytes(Path.Combine(dir, "word_ids.npy")));
        var shapes = Npy.ReadInt64(System.IO.File.ReadAllBytes(Path.Combine(dir, "shape_ids.npy")));
        var nodePtr = Npy.ReadInt64(System.IO.File.ReadAllBytes(Path.Combine(dir, "node_ptr.npy")));
        var from = Npy.ReadInt64(System.IO.File.ReadAllBytes(Path.Combine(dir, "edge_from.npy")));
        var to = Npy.ReadInt64(System.IO.File.ReadAllBytes(Path.Combine(dir, "edge_to.npy")));
        var (attr, attrShape) = Npy.ReadFloat(Path.Combine(dir, "edge_attr.npy"));
        var edgePtr = Npy.ReadInt64(System.IO.File.ReadAllBytes(Path.Combine(dir, "edge_ptr.npy")));
        var width = denseShape[1];
        var edgeWidth = attrShape[1];
        var cols = shape[1];
        if (shape[0] != nodePtr[^1])
        {
            Console.Error.WriteLine(
                $"Expected {shape[0]} rows, the split has {nodePtr[^1]} words."
            );
            return 1;
        }

        double worst = 0;
        var failures = 0;
        var compared = 0L;
        void Compare(float actual, float wanted)
        {
            var diff = Math.Abs(actual - wanted);
            worst = Math.Max(worst, diff);
            compared++;
            if (diff > 1e-4 + (1e-4 * Math.Abs(wanted)))
            {
                failures++;
            }
        }

        for (var d = 0; d + 1 < nodePtr.Length; d++)
        {
            var n0 = (int)nodePtr[d];
            var n = (int)nodePtr[d + 1] - n0;
            var e0 = (int)edgePtr[d];
            var e = (int)edgePtr[d + 1] - e0;
            if (n == 0)
            {
                continue;
            }

            var (nodes, edges) = model.Run(
                n,
                dense[(n0 * width)..((n0 + n) * width)],
                words[n0..(n0 + n)],
                shapes[n0..(n0 + n)],
                [.. from[e0..(e0 + e)].Select(x => (int)x)],
                [.. to[e0..(e0 + e)].Select(x => (int)x)],
                attr[(e0 * edgeWidth)..((e0 + e) * edgeWidth)]
            );
            if (nodes.Length != n * cols)
            {
                Console.Error.WriteLine(
                    $"Expected {cols} columns, C# computes {nodes.Length / n}."
                );
                return 1;
            }

            for (var k = 0; k < nodes.Length; k++)
            {
                Compare(nodes[k], expected[(n0 * cols) + k]);
            }

            if (expectedEdges is not null && edges is not null)
            {
                for (var k = 0; k < edges.Length; k++)
                {
                    Compare(edges[k], expectedEdges[(e0 * 2) + k]);
                }
            }
        }

        Console.WriteLine(
            $"Equivalence: {nodePtr.Length - 1} documents, {compared} outputs, largest difference {worst:G3}, {failures} beyond tolerance."
        );
        return failures == 0 ? 0 : 1;
    }
}

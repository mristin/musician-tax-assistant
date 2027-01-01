using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Classification;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>One document of an exported split.</summary>
public sealed record ExportedDocument
{
    public required string DocumentId { get; init; }

    public required string World { get; init; }

    public required string Kind { get; init; }

    public required string Severity { get; init; }

    public required string Class { get; init; }

    public required string PredictedClass { get; init; }

    public required int Nodes { get; init; }

    public required int Edges { get; init; }
}

/// <summary>The manifest of an extraction export (<c>extraction.json</c>).</summary>
public sealed record ExtractionManifest
{
    public required string Dataset { get; init; }

    public required string ClassifierVersion { get; init; }

    public required IReadOnlyList<string> Tags { get; init; }

    public required IReadOnlyList<string> NodeNames { get; init; }

    public required IReadOnlyList<string> EdgeNames { get; init; }

    public required string VocabularyHash { get; init; }

    public required int WordVocabulary { get; init; }

    public required int ShapeVocabulary { get; init; }

    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Applicable { get; init; }

    public required IReadOnlyDictionary<string, int> Documents { get; init; }

    public required IReadOnlyList<string> Missing { get; init; }
}

/// <summary>Writes word graphs and their labels for training (<c>mtax extract export</c>).</summary>
public static class ExtractionExport
{
    private sealed record Item(
        DocumentRecord Record,
        WordGraph Graph,
        GraphLabels Labels,
        string PredictedClass
    );

    public static ExtractionManifest Run(
        string datasetDir,
        string ingestedDir,
        string classifierDir,
        string outDir,
        Action<string>? progress = null
    )
    {
        var data = DatasetLabels.Load(datasetDir);
        using var classifierModel = ClassifierModel.Load(classifierDir, useFusion: true);
        var classifier = new DocumentClassifier(classifierModel);
        var items = new ConcurrentDictionary<string, Item>(StringComparer.Ordinal);
        var missing = new ConcurrentBag<string>();
        var done = 0;
        Parallel.ForEach(data.Documents, d =>
        {
            var path = Path.Combine(ingestedDir, d.Id + ".json");
            if (!File.Exists(path))
            {
                missing.Add(d.Id);
                return;
            }

            var doc = Json.Read<IngestedDocument>(path);
            var profile = data.ProfilesByWorld.GetValueOrDefault(d.WorldId);
            var classification = classifier.Classify(doc, profile);
            var cls = ClosedClass(classification);
            var graph = GraphBuilder.Build(doc, profile, cls, classification.Subtype.Value);
            var annotation = Json.Read<DocumentAnnotation>(
                Path.Combine(datasetDir, "annotations", d.Id + ".json")
            );
            items[d.Id] = new Item(d, graph, ExtractionLabels.Of(graph, annotation), cls);
            var n = Interlocked.Increment(ref done);
            if (n % 500 == 0)
            {
                progress?.Invoke($"{n}/{data.Documents.Count} documents");
            }
        });
        var vocabulary = ExtractionVocabulary.Build(
            data.Documents.Where(d => d.Split == "train" && items.ContainsKey(d.Id))
                .Select(d => items[d.Id].Graph)
        );
        progress?.Invoke(
            $"vocabulary: {vocabulary.Words.Count} words, {vocabulary.Shapes.Count} shapes"
        );
        var applicable = Applicable(datasetDir, data.Documents.Where(d => d.Split == "train"));
        Directory.CreateDirectory(outDir);
        File.WriteAllBytes(
            Path.Combine(outDir, "vocabulary.json"),
            Json.ToBytes(vocabulary, indented: false)
        );
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (
            var split in data
                .Documents.Select(d => d.Split)
                .Distinct()
                .Order(StringComparer.Ordinal)
        )
        {
            var docs = data
                .Documents.Where(d => d.Split == split && items.ContainsKey(d.Id))
                .Select(d => items[d.Id])
                .ToList();
            WriteSplit(Path.Combine(outDir, split), docs, vocabulary, data);
            counts[split] = docs.Count;
            progress?.Invoke(
                $"{split}: {docs.Count} documents, {docs.Sum(i => i.Graph.Count)} words"
            );
        }

        var manifest = new ExtractionManifest
        {
            Dataset = Json.Read<DatasetManifest>(Path.Combine(datasetDir, "dataset.json")).Name,
            ClassifierVersion = classifierModel.Spec.ModelVersion,
            Tags = Tags.Names,
            NodeNames = GraphBuilder.NodeNames,
            EdgeNames = GraphBuilder.EdgeNames,
            VocabularyHash = vocabulary.Hash(),
            WordVocabulary = vocabulary.Words.Count,
            ShapeVocabulary = vocabulary.Shapes.Count,
            Applicable = applicable,
            Documents = counts,
            Missing = [.. missing.Order(StringComparer.Ordinal)],
        };
        File.WriteAllBytes(Path.Combine(outDir, "extraction.json"), Json.ToBytes(manifest));
        return manifest;
    }

    /// <summary>The class extraction assumes: the e-invoice rule or the closed-set class head.</summary>
    public static string ClosedClass(DocumentClassification c) =>
        c.FromEInvoice ? "invoice" : c.ClassHead.Value;

    /// <summary>
    /// Fields that apply to each class: a header field if some train document of the class
    /// does not mark it not applicable; a table if some train document of the class has rows.
    /// </summary>
    public static SortedDictionary<string, IReadOnlyList<string>> Applicable(
        string datasetDir,
        IEnumerable<DocumentRecord> train
    )
    {
        var result = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        foreach (var d in train)
        {
            var annotation = Json.Read<DocumentAnnotation>(
                Path.Combine(datasetDir, "annotations", d.Id + ".json")
            );
            var cls = DatasetLabels.Snake(annotation.Class.ToString());
            if (!result.TryGetValue(cls, out var set))
            {
                set = new SortedSet<string>(StringComparer.Ordinal);
                result[cls] = set;
            }

            var node = JsonSerializer.SerializeToNode(annotation.Fields, Json.Compact)!.AsObject();
            foreach (var (key, value) in node)
            {
                if (value is JsonObject o && (string?)o["state"] != FieldStates.NotApplicable)
                {
                    set.Add(key);
                }
                else if (value is JsonArray a && a.Count > 0)
                {
                    set.Add(key);
                }
            }
        }

        return new SortedDictionary<string, IReadOnlyList<string>>(
            result.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)[.. kv.Value]),
            StringComparer.Ordinal
        );
    }

    private static void WriteSplit(
        string dir,
        List<Item> items,
        ExtractionVocabulary vocabulary,
        DatasetLabels data
    )
    {
        Directory.CreateDirectory(dir);
        var width = GraphBuilder.NodeNames.Count;
        var edgeWidth = GraphBuilder.EdgeNames.Count;
        var nodes = items.Sum(i => i.Graph.Count);
        var edges = items.Sum(i => i.Graph.EdgeFrom.Length);
        var dense = new float[(long)nodes * width];
        var words = new long[nodes];
        var shapes = new long[nodes];
        var tags = new int[nodes];
        var nodePtr = new long[items.Count + 1];
        var from = new long[edges];
        var to = new long[edges];
        var attr = new float[(long)edges * edgeWidth];
        var entity = new int[edges];
        var row = new int[edges];
        var edgePtr = new long[items.Count + 1];
        var docs = new List<ExportedDocument>();
        int n = 0,
            e = 0;
        for (var k = 0; k < items.Count; k++)
        {
            var (record, g, labels, predicted) = items[k];
            Array.Copy(g.Dense, 0, dense, (long)n * width, g.Dense.Length);
            Array.Copy(g.WordIds(vocabulary), 0, words, n, g.Count);
            Array.Copy(g.ShapeIds(vocabulary), 0, shapes, n, g.Count);
            Array.Copy(labels.Tags, 0, tags, n, g.Count);
            for (var j = 0; j < g.EdgeFrom.Length; j++)
            {
                from[e + j] = g.EdgeFrom[j];
                to[e + j] = g.EdgeTo[j];
            }

            Array.Copy(g.EdgeAttr, 0, attr, (long)e * edgeWidth, g.EdgeAttr.Length);
            Array.Copy(labels.SameEntity, 0, entity, e, g.EdgeFrom.Length);
            Array.Copy(labels.SameRow, 0, row, e, g.EdgeFrom.Length);
            n += g.Count;
            e += g.EdgeFrom.Length;
            nodePtr[k + 1] = n;
            edgePtr[k + 1] = e;
            var t = data.Labels[record.Id];
            docs.Add(
                new ExportedDocument
                {
                    DocumentId = record.Id,
                    World = record.WorldId,
                    Kind = t.Kind,
                    Severity = t.Severity,
                    Class = t.Class,
                    PredictedClass = predicted,
                    Nodes = g.Count,
                    Edges = g.EdgeFrom.Length,
                }
            );
        }

        File.WriteAllBytes(Path.Combine(dir, "node_dense.npy"), Npy.Write(dense, nodes, width));
        File.WriteAllBytes(Path.Combine(dir, "word_ids.npy"), Npy.Write(words));
        File.WriteAllBytes(Path.Combine(dir, "shape_ids.npy"), Npy.Write(shapes));
        File.WriteAllBytes(Path.Combine(dir, "node_tags.npy"), Npy.Write(tags));
        File.WriteAllBytes(Path.Combine(dir, "node_ptr.npy"), Npy.Write(nodePtr));
        File.WriteAllBytes(Path.Combine(dir, "edge_from.npy"), Npy.Write(from));
        File.WriteAllBytes(Path.Combine(dir, "edge_to.npy"), Npy.Write(to));
        File.WriteAllBytes(Path.Combine(dir, "edge_attr.npy"), Npy.Write(attr, edges, edgeWidth));
        File.WriteAllBytes(Path.Combine(dir, "edge_entity.npy"), Npy.Write(entity));
        File.WriteAllBytes(Path.Combine(dir, "edge_row.npy"), Npy.Write(row));
        File.WriteAllBytes(Path.Combine(dir, "edge_ptr.npy"), Npy.Write(edgePtr));
        File.WriteAllBytes(Path.Combine(dir, "documents.jsonl"), Json.ToJsonLines(docs));
    }
}

using System.Collections.Concurrent;
using MusicianTax.Schema;

namespace MusicianTax.Features;

/// <summary>The features of one document.</summary>
public sealed record DocumentFeatures(NormalizedText Text, SparseVector Tfidf, float[] Dense);

/// <summary>Computes the features of a document as training and run time both do.</summary>
public sealed class Featurizer(Vocabulary vocabulary)
{
    private readonly TextVectorizer _vectorizer = new(vocabulary);

    public TextVectorizer Vectorizer => _vectorizer;

    public DocumentFeatures Compute(IngestedDocument doc, UserProfile? profile)
    {
        var text = TextNormalizer.Normalize(doc, profile);
        return new DocumentFeatures(
            text,
            _vectorizer.Vectorize(text),
            DenseFeatures.Compute(doc, text)
        );
    }
}

/// <summary><c>features.json</c>: what an export contains.</summary>
public sealed record FeatureManifest
{
    public required string Dataset { get; init; }

    public required string VocabularyHash { get; init; }

    public required int TextDimension { get; init; }

    public required IReadOnlyList<string> DenseNames { get; init; }

    public required IReadOnlyDictionary<string, int> Documents { get; init; }

    /// <summary>Documents without an ingested record (left out).</summary>
    public required IReadOnlyList<string> Missing { get; init; }
}

/// <summary>
/// <c>mtax features export</c> (DESIGN.md §7.4.3): vocabulary from <c>train</c>, then per
/// split the CSR TF-IDF matrix, the dense matrix and the labels.
/// </summary>
public static class FeatureExport
{
    public static FeatureManifest Run(
        string datasetDir,
        string ingestedDir,
        string outDir,
        Action<string>? progress = null
    )
    {
        var data = DatasetLabels.Load(datasetDir);
        progress?.Invoke($"labels of {data.Documents.Count} documents");
        var texts = new ConcurrentDictionary<string, (IngestedDocument Doc, NormalizedText Text)>(
            StringComparer.Ordinal
        );
        var missing = new ConcurrentBag<string>();
        Parallel.ForEach(data.Documents, d =>
        {
            var path = Path.Combine(ingestedDir, d.Id + ".json");
            if (!File.Exists(path))
            {
                missing.Add(d.Id);
                return;
            }

            var doc = Json.Read<IngestedDocument>(path);
            texts[d.Id] = (
                doc,
                TextNormalizer.Normalize(doc, data.ProfilesByWorld.GetValueOrDefault(d.WorldId))
            );
        });
        progress?.Invoke($"normalized {texts.Count} documents ({missing.Count} missing)");
        var train = data
            .Documents.Where(d => d.Split == "train" && texts.ContainsKey(d.Id))
            .Select(d => texts[d.Id].Text);
        var vocabulary = Vocabulary.Build(train, new TextFeatureSettings());
        progress?.Invoke(
            $"vocabulary: {vocabulary.WordTerms.Count} word terms, {vocabulary.CharTerms.Count} char terms"
        );
        Directory.CreateDirectory(outDir);
        File.WriteAllBytes(
            Path.Combine(outDir, "vocabulary.json"),
            Json.ToBytes(vocabulary, indented: false)
        );
        var vectorizer = new TextVectorizer(vocabulary);
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (
            var split in data
                .Documents.Select(d => d.Split)
                .Distinct()
                .Order(StringComparer.Ordinal)
        )
        {
            var docs = data
                .Documents.Where(d => d.Split == split && texts.ContainsKey(d.Id))
                .ToList();
            var rows = new (SparseVector Tfidf, float[] Dense)[docs.Count];
            Parallel.For(0, docs.Count, i =>
            {
                var (doc, text) = texts[docs[i].Id];
                rows[i] = (vectorizer.Vectorize(text), DenseFeatures.Compute(doc, text));
            });
            WriteSplit(Path.Combine(outDir, split), rows, [.. docs.Select(d => data.Labels[d.Id])]);
            counts[split] = docs.Count;
            progress?.Invoke($"{split}: {docs.Count} documents");
        }

        var manifest = new FeatureManifest
        {
            Dataset = Json.Read<DatasetManifest>(Path.Combine(datasetDir, "dataset.json")).Name,
            VocabularyHash = vocabulary.Hash(),
            TextDimension = vocabulary.Dimension,
            DenseNames = DenseFeatures.Names,
            Documents = counts,
            Missing = [.. missing.Order(StringComparer.Ordinal)],
        };
        File.WriteAllBytes(Path.Combine(outDir, "features.json"), Json.ToBytes(manifest));
        return manifest;
    }

    private static void WriteSplit(
        string dir,
        (SparseVector Tfidf, float[] Dense)[] rows,
        IReadOnlyList<DocumentLabels> labels
    )
    {
        Directory.CreateDirectory(dir);
        var nnz = rows.Sum(r => r.Tfidf.Indices.Length);
        var values = new float[nnz];
        var indices = new int[nnz];
        var indptr = new long[rows.Length + 1];
        var denseWidth = DenseFeatures.Names.Count;
        var dense = new float[rows.Length * denseWidth];
        var k = 0;
        for (var i = 0; i < rows.Length; i++)
        {
            var (t, d) = rows[i];
            Array.Copy(t.Values, 0, values, k, t.Values.Length);
            Array.Copy(t.Indices, 0, indices, k, t.Indices.Length);
            k += t.Indices.Length;
            indptr[i + 1] = k;
            Array.Copy(d, 0, dense, i * denseWidth, denseWidth);
        }

        File.WriteAllBytes(Path.Combine(dir, "text_data.npy"), Npy.Write(values, nnz));
        File.WriteAllBytes(Path.Combine(dir, "text_indices.npy"), Npy.Write(indices));
        File.WriteAllBytes(Path.Combine(dir, "text_indptr.npy"), Npy.Write(indptr));
        File.WriteAllBytes(
            Path.Combine(dir, "dense.npy"),
            Npy.Write(dense, rows.Length, denseWidth)
        );
        File.WriteAllBytes(Path.Combine(dir, "labels.jsonl"), Json.ToJsonLines(labels));
    }
}

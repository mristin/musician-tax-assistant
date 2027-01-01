using System.Text.Json.Serialization;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Classification;

/// <summary>One linear head in <c>model.json</c>.</summary>
public sealed record LinearHeadSpec
{
    public required IReadOnlyList<string> Labels { get; init; }

    public required double C { get; init; }

    public required IReadOnlyDictionary<string, double> ValidationMacroF1ByC { get; init; }

    public required string Weights { get; init; }

    public required string WeightsSha256 { get; init; }

    public required IReadOnlyList<double> Bias { get; init; }
}

/// <summary>The out-of-scope detector in <c>model.json</c> (DESIGN.md §7.4.5).</summary>
public sealed record OutOfScopeSpec
{
    public required int K { get; init; }

    public required double InScopeAccept { get; init; }

    public required double Threshold { get; init; }

    /// <summary>
    /// The similarity threshold of a predicted class, where it is lower than
    /// <see cref="Threshold"/>: it keeps 95 % of the class's train documents scored against
    /// the other layout families (D47). Empty (older models): <see cref="Threshold"/> for
    /// every class.
    /// </summary>
    public IReadOnlyDictionary<string, double> ClassThresholds { get; init; } =
        new Dictionary<string, double>(StringComparer.Ordinal);

    /// <summary>The similarity threshold for a document predicted as <paramref name="cls"/> (D47).</summary>
    public double ThresholdFor(string cls) =>
        ClassThresholds.TryGetValue(cls, out var t) ? Math.Min(t, Threshold) : Threshold;

    /// <summary>
    /// The fewest words that read as an amount (<see cref="DenseFeatures.AmountCount"/>) an
    /// in-scope document prints; fewer means out of scope (D41). 0 (older models): no rule.
    /// </summary>
    public int MinAmounts { get; init; }

    public required string Data { get; init; }

    public required string Indices { get; init; }

    public required string Indptr { get; init; }

    public required IReadOnlyDictionary<string, string> Sha256 { get; init; }
}

/// <summary>A LightGBM fusion head in <c>model.json</c> (M2): ONNX over SVM scores and dense features.</summary>
public sealed record FusionHeadSpec
{
    public required IReadOnlyList<string> Labels { get; init; }

    public required string Onnx { get; init; }

    public required string OnnxSha256 { get; init; }
}

/// <summary><c>model.json</c>: the shipped classifier.</summary>
public sealed record ModelSpec
{
    public required string ModelVersion { get; init; }

    public required string Kind { get; init; }

    public required string Dataset { get; init; }

    public required string VocabularyHash { get; init; }

    public required IReadOnlyList<string> DenseNames { get; init; }

    public required IReadOnlyDictionary<string, LinearHeadSpec> Heads { get; init; }

    public IReadOnlyDictionary<string, FusionHeadSpec>? Fusion { get; init; }

    public required IReadOnlyDictionary<
        string,
        IReadOnlyList<string>
    > SubtypesOfClass { get; init; }

    public required OutOfScopeSpec OutOfScope { get; init; }

    [JsonPropertyName("training")]
    public required System.Text.Json.Nodes.JsonObject Training { get; init; }
}

/// <summary>A linear head: raw score = W·x + b for every label.</summary>
public sealed class LinearHead
{
    private readonly float[] _weights;
    private readonly double[] _bias;
    private readonly int _dimension;

    public LinearHead(LinearHeadSpec spec, float[] weights, int dimension)
    {
        Labels = spec.Labels;
        _weights = weights;
        _bias = [.. spec.Bias];
        _dimension = dimension;
        if (weights.Length != Labels.Count * dimension || _bias.Length != Labels.Count)
        {
            throw new InvalidDataException("Weights do not match the labels and the vocabulary.");
        }
    }

    public IReadOnlyList<string> Labels { get; }

    public double[] Scores(SparseVector x)
    {
        var s = new double[Labels.Count];
        for (var c = 0; c < s.Length; c++)
        {
            s[c] = x.Dot(_weights.AsSpan(c * _dimension, _dimension)) + _bias[c];
        }

        return s;
    }

    /// <summary>The terms that added most to the score of <paramref name="label"/>.</summary>
    public IReadOnlyList<(int Index, double Weight)> Top(SparseVector x, int label, int count)
    {
        var row = _weights.AsSpan(label * _dimension, _dimension);
        var list = new List<(int, double)>(x.Indices.Length);
        for (var k = 0; k < x.Indices.Length; k++)
        {
            list.Add((x.Indices[k], x.Values[k] * (double)row[x.Indices[k]]));
        }

        return [.. list.OrderByDescending(t => t.Item2).ThenBy(t => t.Item1).Take(count)];
    }
}

/// <summary>
/// Out-of-scope score: mean cosine similarity to the <c>k</c> nearest training documents
/// (DESIGN.md §7.4.5).
/// </summary>
public sealed class NearestNeighbours
{
    private readonly float[] _data;
    private readonly int[] _indices;
    private readonly long[] _indptr;
    private readonly double[] _norms;

    public NearestNeighbours(float[] data, int[] indices, long[] indptr, int k)
    {
        _data = data;
        _indices = indices;
        _indptr = indptr;
        K = k;
        _norms = new double[indptr.Length - 1];
        for (var r = 0; r < _norms.Length; r++)
        {
            double s = 0;
            for (var p = indptr[r]; p < indptr[r + 1]; p++)
            {
                s += data[p] * (double)data[p];
            }

            _norms[r] = Math.Sqrt(s);
        }
    }

    public int K { get; }

    public int Count => _norms.Length;

    public double Similarity(SparseVector x, int dimension)
    {
        var dense = new float[dimension];
        double qn = 0;
        for (var k = 0; k < x.Indices.Length; k++)
        {
            dense[x.Indices[k]] = x.Values[k];
            qn += x.Values[k] * (double)x.Values[k];
        }

        qn = Math.Sqrt(qn);
        var sims = new double[_norms.Length];
        for (var r = 0; r < sims.Length; r++)
        {
            double s = 0;
            for (var p = _indptr[r]; p < _indptr[r + 1]; p++)
            {
                s += _data[p] * (double)dense[_indices[p]];
            }

            sims[r] = s / (Math.Max(qn, 1e-12) * Math.Max(_norms[r], 1e-12));
        }

        Array.Sort(sims);
        double sum = 0;
        var n = Math.Min(K, sims.Length);
        for (var i = 0; i < n; i++)
        {
            sum += sims[sims.Length - 1 - i];
        }

        return n == 0 ? 0 : sum / n;
    }
}

/// <summary>The loaded classifier: vocabulary, heads and the out-of-scope detector.</summary>
public sealed class ClassifierModel : IDisposable
{
    private ClassifierModel(
        ModelSpec spec,
        Featurizer featurizer,
        IReadOnlyDictionary<string, LinearHead> heads,
        NearestNeighbours neighbours,
        FusionModel? fusion
    )
    {
        Spec = spec;
        Featurizer = featurizer;
        Heads = heads;
        Neighbours = neighbours;
        Fusion = fusion;
    }

    public ModelSpec Spec { get; }

    public Featurizer Featurizer { get; }

    public IReadOnlyDictionary<string, LinearHead> Heads { get; }

    public NearestNeighbours Neighbours { get; }

    public FusionModel? Fusion { get; }

    public int Dimension => Featurizer.Vectorizer.Vocabulary.Dimension;

    /// <summary>Load <c>model.json</c> and its files; hashes are checked.</summary>
    public static ClassifierModel Load(string dir, bool useFusion = true)
    {
        var spec = Json.Read<ModelSpec>(Path.Combine(dir, "model.json"));
        var vocabulary = Vocabulary.Load(Path.Combine(dir, "vocabulary.json"));
        if (vocabulary.Hash() != spec.VocabularyHash)
        {
            throw new InvalidDataException("The vocabulary does not match the model.");
        }

        var dim = vocabulary.Dimension;
        var heads = new Dictionary<string, LinearHead>(StringComparer.Ordinal);
        foreach (var (name, h) in spec.Heads)
        {
            var bytes = ReadChecked(dir, h.Weights, h.WeightsSha256);
            heads[name] = new LinearHead(h, Npy.ReadFloat(bytes).Data, dim);
        }

        var o = spec.OutOfScope;
        var data = Npy.ReadFloat(ReadChecked(dir, o.Data, o.Sha256["data"])).Data;
        var indices = Npy.ReadInt32(ReadChecked(dir, o.Indices, o.Sha256["indices"]));
        var indptr = Npy.ReadInt64(ReadChecked(dir, o.Indptr, o.Sha256["indptr"]));
        var fusion = useFusion && spec.Fusion is { Count: > 0 } f ? FusionModel.Load(dir, f) : null;
        return new ClassifierModel(
            spec,
            new Featurizer(vocabulary),
            heads,
            new NearestNeighbours(data, indices, indptr, o.K),
            fusion
        );
    }

    private static byte[] ReadChecked(string dir, string file, string sha256)
    {
        var bytes = File.ReadAllBytes(Path.Combine(dir, file));
        var actual = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
        return actual != sha256
            ? throw new InvalidDataException(
                $"{file}: SHA-256 mismatch (an LFS pointer? run `git lfs pull`)."
            )
            : bytes;
    }

    public void Dispose() => Fusion?.Dispose();
}

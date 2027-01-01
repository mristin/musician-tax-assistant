using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>The specification of a shipped extractor (<c>model.json</c>).</summary>
public sealed record ExtractorSpec
{
    public required string ModelVersion { get; init; }

    /// <summary><c>lightgbm_tagger</c> (M1) or <c>graph_network</c> (M2).</summary>
    public required string Kind { get; init; }

    public required string Dataset { get; init; }

    public required IReadOnlyList<string> Tags { get; init; }

    /// <summary>The tag index of each output column of the node head.</summary>
    public required IReadOnlyList<int> OutputTags { get; init; }

    public required IReadOnlyList<string> NodeNames { get; init; }

    public required IReadOnlyList<string> EdgeNames { get; init; }

    public required string Vocabulary { get; init; }

    public required string VocabularyHash { get; init; }

    public required string Onnx { get; init; }

    public required string OnnxSha256 { get; init; }

    /// <summary>The fields that apply to each class (seen in <c>train</c>).</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Applicable { get; init; }

    public JsonObject? Training { get; init; }
}

/// <summary>A loaded extractor: the ONNX tagger, its vocabulary and the applicability table.</summary>
public sealed class ExtractorModel : IDisposable
{
    private readonly InferenceSession _session;

    private ExtractorModel(
        ExtractorSpec spec,
        ExtractionVocabulary vocabulary,
        InferenceSession session
    )
    {
        Spec = spec;
        Vocabulary = vocabulary;
        _session = session;
    }

    public ExtractorSpec Spec { get; }

    public ExtractionVocabulary Vocabulary { get; }

    public bool IsGraph => Spec.Kind == "graph_network";

    public static ExtractorModel Load(string dir)
    {
        var spec = Json.Read<ExtractorSpec>(Path.Combine(dir, "model.json"));
        if (!spec.Tags.SequenceEqual(Extraction.Tags.Names))
        {
            throw new InvalidDataException("The model's tags differ from this build's tags.");
        }

        if (
            !spec.NodeNames.SequenceEqual(GraphBuilder.NodeNames)
            || !spec.EdgeNames.SequenceEqual(GraphBuilder.EdgeNames)
        )
        {
            throw new InvalidDataException(
                "The model's features differ from this build's features."
            );
        }

        var vocabulary = Json.Read<ExtractionVocabulary>(Path.Combine(dir, spec.Vocabulary));
        if (vocabulary.Hash() != spec.VocabularyHash)
        {
            throw new InvalidDataException("The extraction vocabulary does not match its hash.");
        }

        var bytes = File.ReadAllBytes(Path.Combine(dir, spec.Onnx));
        if (Convert.ToHexStringLower(SHA256.HashData(bytes)) != spec.OnnxSha256)
        {
            throw new InvalidDataException(
                $"{spec.Onnx} does not match its SHA-256 (is it a Git LFS pointer? run `git lfs pull`)."
            );
        }

        using var options = new SessionOptions
        {
            IntraOpNumThreads = 1,
            InterOpNumThreads = 1,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
        };
        return new ExtractorModel(spec, vocabulary, new InferenceSession(bytes, options));
    }

    /// <summary>The fields that apply to a class; null if the class was not seen.</summary>
    public IReadOnlySet<string>? ApplicableTo(string cls) =>
        Spec.Applicable.TryGetValue(cls, out var fields)
            ? fields.ToHashSet(StringComparer.Ordinal)
            : null;

    /// <summary>
    /// Tag probabilities [nodes × tags] and, for the graph network, edge probabilities
    /// [edges × 2] (same entity, same row).
    /// </summary>
    public (float[] Nodes, float[]? Edges) Score(WordGraph graph)
    {
        var n = graph.Count;
        var tagCount = Extraction.Tags.All.Count;
        if (n == 0)
        {
            return ([], IsGraph ? [] : null);
        }

        var (raw, edges) = Run(
            n,
            graph.Dense,
            IsGraph ? graph.WordIds(Vocabulary) : [],
            IsGraph ? graph.ShapeIds(Vocabulary) : [],
            graph.EdgeFrom,
            graph.EdgeTo,
            graph.EdgeAttr
        );
        var columns = Spec.OutputTags.Count;
        var probs = new float[n * tagCount];
        for (var i = 0; i < n; i++)
        {
            for (var c = 0; c < columns; c++)
            {
                probs[i * tagCount + Spec.OutputTags[c]] = raw[i * columns + c];
            }
        }

        return (probs, edges);
    }

    /// <summary>
    /// The raw model outputs: node probabilities [nodes × output columns] and, for the
    /// graph network, edge probabilities [edges × 2]. Used by the equivalence test.
    /// </summary>
    public (float[] Nodes, float[]? Edges) Run(
        int n,
        float[] dense,
        long[] wordIds,
        long[] shapeIds,
        int[] edgeFrom,
        int[] edgeTo,
        float[] edgeAttr
    )
    {
        var width = GraphBuilder.NodeNames.Count;
        var inputs = new List<NamedOnnxValue>();
        if (IsGraph)
        {
            var e = edgeFrom.Length;
            var edgeIndex = new long[2 * e];
            for (var k = 0; k < e; k++)
            {
                edgeIndex[k] = edgeFrom[k];
                edgeIndex[e + k] = edgeTo[k];
            }

            inputs.Add(
                NamedOnnxValue.CreateFromTensor(
                    "node_dense",
                    new DenseTensor<float>(dense, [n, width])
                )
            );
            inputs.Add(
                NamedOnnxValue.CreateFromTensor("word_ids", new DenseTensor<long>(wordIds, [n]))
            );
            inputs.Add(
                NamedOnnxValue.CreateFromTensor("shape_ids", new DenseTensor<long>(shapeIds, [n]))
            );
            inputs.Add(
                NamedOnnxValue.CreateFromTensor(
                    "edge_index",
                    new DenseTensor<long>(edgeIndex, [2, e])
                )
            );
            inputs.Add(
                NamedOnnxValue.CreateFromTensor(
                    "edge_attr",
                    new DenseTensor<float>(edgeAttr, [e, GraphBuilder.EdgeNames.Count])
                )
            );
        }
        else
        {
            inputs.Add(
                NamedOnnxValue.CreateFromTensor("input", new DenseTensor<float>(dense, [n, width]))
            );
        }

        using var results = _session.Run(inputs);
        if (IsGraph)
        {
            return (
                [.. results.First(r => r.Name == "node_probs").AsEnumerable<float>()],
                [.. results.First(r => r.Name == "edge_probs").AsEnumerable<float>()]
            );
        }

        return ([.. results[results.Count - 1].AsEnumerable<float>()], null);
    }

    public void Dispose() => _session.Dispose();
}

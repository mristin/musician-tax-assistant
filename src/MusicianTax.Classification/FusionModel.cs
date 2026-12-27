using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace MusicianTax.Classification;

/// <summary>
/// M2 (DESIGN.md §7.4.4): one LightGBM model per head, exported to ONNX, over the SVM
/// scores of every head and the dense features.
/// </summary>
public sealed class FusionModel : IDisposable
{
    private readonly Dictionary<
        string,
        (InferenceSession Session, IReadOnlyList<string> Labels)
    > _heads;

    private FusionModel(Dictionary<string, (InferenceSession, IReadOnlyList<string>)> heads) =>
        _heads = heads;

    public IReadOnlyCollection<string> HeadNames => _heads.Keys;

    public static FusionModel Load(string dir, IReadOnlyDictionary<string, FusionHeadSpec> specs)
    {
        var heads = new Dictionary<string, (InferenceSession, IReadOnlyList<string>)>(
            StringComparer.Ordinal
        );
        foreach (var (name, spec) in specs)
        {
            var bytes = File.ReadAllBytes(Path.Combine(dir, spec.Onnx));
            var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
            if (sha != spec.OnnxSha256)
            {
                throw new InvalidDataException(
                    $"{spec.Onnx}: SHA-256 mismatch (an LFS pointer? run `git lfs pull`)."
                );
            }

            using var options = new SessionOptions
            {
                IntraOpNumThreads = 1,
                InterOpNumThreads = 1,
                ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
                // The converter declares the label output with shape {1}; the warning about it is noise.
                LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
            };
            heads[name] = (new InferenceSession(bytes, options), spec.Labels);
        }

        return new FusionModel(heads);
    }

    public bool Has(string head) => _heads.ContainsKey(head);

    /// <summary>Class probabilities of <paramref name="head"/> for one input row.</summary>
    public double[] Scores(string head, float[] input)
    {
        var (session, labels) = _heads[head];
        var name = session.InputMetadata.Keys.First();
        var tensor = new DenseTensor<float>(input, [1, input.Length]);
        using var results = session.Run([NamedOnnxValue.CreateFromTensor(name, tensor)]);
        var probabilities = results[results.Count - 1].AsTensor<float>();
        var s = new double[labels.Count];
        for (var c = 0; c < s.Length; c++)
        {
            s[c] = probabilities[0, c];
        }

        return s;
    }

    public void Dispose()
    {
        foreach (var (session, _) in _heads.Values)
        {
            session.Dispose();
        }
    }
}

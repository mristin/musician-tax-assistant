namespace MusicianTax.Features;

/// <summary>A sparse vector: sorted indices and their values.</summary>
public sealed record SparseVector(int[] Indices, float[] Values, int Dimension)
{
    /// <summary>Dot product with a dense vector.</summary>
    public double Dot(ReadOnlySpan<float> dense)
    {
        double s = 0;
        for (var k = 0; k < Indices.Length; k++)
        {
            s += Values[k] * (double)dense[Indices[k]];
        }

        return s;
    }

    /// <summary>Dot product with another sparse vector.</summary>
    public double Dot(SparseVector other)
    {
        double s = 0;
        int i = 0,
            j = 0;
        while (i < Indices.Length && j < other.Indices.Length)
        {
            if (Indices[i] == other.Indices[j])
            {
                s += Values[i] * (double)other.Values[j];
                i++;
                j++;
            }
            else if (Indices[i] < other.Indices[j])
            {
                i++;
            }
            else
            {
                j++;
            }
        }

        return s;
    }
}

/// <summary>
/// TF-IDF over the vocabulary: sublinear TF (1 + ln tf) × smoothed IDF
/// (ln((1 + N) / (1 + df)) + 1), each block L2-normalized, blocks weighted 1/√2 each.
/// </summary>
public sealed class TextVectorizer
{
    private readonly Vocabulary _vocabulary;
    private readonly Dictionary<string, int> _word;
    private readonly Dictionary<string, int> _char;
    private readonly double[] _idf;

    public TextVectorizer(Vocabulary vocabulary)
    {
        _vocabulary = vocabulary;
        _word = new Dictionary<string, int>(vocabulary.WordTerms.Count, StringComparer.Ordinal);
        for (var i = 0; i < vocabulary.WordTerms.Count; i++)
        {
            _word[vocabulary.WordTerms[i]] = i;
        }

        _char = new Dictionary<string, int>(vocabulary.CharTerms.Count, StringComparer.Ordinal);
        for (var i = 0; i < vocabulary.CharTerms.Count; i++)
        {
            _char[vocabulary.CharTerms[i]] = i;
        }

        _idf = new double[vocabulary.Dimension];
        var n = vocabulary.Documents;
        for (var i = 0; i < vocabulary.WordDf.Count; i++)
        {
            _idf[i] = Math.Log((1.0 + n) / (1.0 + vocabulary.WordDf[i])) + 1;
        }

        var offset = vocabulary.WordTerms.Count;
        for (var i = 0; i < vocabulary.CharDf.Count; i++)
        {
            _idf[offset + i] = Math.Log((1.0 + n) / (1.0 + vocabulary.CharDf[i])) + 1;
        }
    }

    public Vocabulary Vocabulary => _vocabulary;

    /// <summary>The name of a dimension, for explanations (<c>w:term</c> or <c>c:term</c>).</summary>
    public string TermName(int index) =>
        index < _vocabulary.WordTerms.Count
            ? "w:" + _vocabulary.WordTerms[index]
            : "c:" + _vocabulary.CharTerms[index - _vocabulary.WordTerms.Count];

    public SparseVector Vectorize(NormalizedText text)
    {
        var counts = new Dictionary<int, int>();
        foreach (var term in TextTerms.WordTerms(text))
        {
            if (_word.TryGetValue(term, out var i))
            {
                counts[i] = counts.GetValueOrDefault(i) + 1;
            }
        }

        var offset = _vocabulary.WordTerms.Count;
        foreach (var term in TextTerms.CharTerms(text, _vocabulary.Settings))
        {
            if (_char.TryGetValue(term, out var i))
            {
                counts[offset + i] = counts.GetValueOrDefault(offset + i) + 1;
            }
        }

        var indices = counts.Keys.Order().ToArray();
        var weights = new double[indices.Length];
        double wordNorm = 0,
            charNorm = 0;
        for (var k = 0; k < indices.Length; k++)
        {
            var w = (1 + Math.Log(counts[indices[k]])) * _idf[indices[k]];
            weights[k] = w;
            if (indices[k] < offset)
            {
                wordNorm += w * w;
            }
            else
            {
                charNorm += w * w;
            }
        }

        var blockWeight = 1 / Math.Sqrt(2);
        wordNorm = wordNorm > 0 ? blockWeight / Math.Sqrt(wordNorm) : 0;
        charNorm = charNorm > 0 ? blockWeight / Math.Sqrt(charNorm) : 0;
        var values = new float[indices.Length];
        for (var k = 0; k < indices.Length; k++)
        {
            values[k] = (float)(weights[k] * (indices[k] < offset ? wordNorm : charNorm));
        }

        return new SparseVector(indices, values, _vocabulary.Dimension);
    }
}

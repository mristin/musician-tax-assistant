namespace MusicianTax.Evaluation;

/// <summary>Edit distances for CER and WER.</summary>
public static class TextMetrics
{
    /// <summary>The Levenshtein distance between two strings (by UTF-16 code unit; our texts are BMP).</summary>
    public static int Levenshtein(string a, string b) => Levenshtein(a.AsSpan(), b.AsSpan());

    /// <summary>The Levenshtein distance between two sequences.</summary>
    public static int Levenshtein<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b)
        where T : IEquatable<T>
    {
        if (a.Length == 0)
        {
            return b.Length;
        }

        if (b.Length == 0)
        {
            return a.Length;
        }

        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1].Equals(b[j - 1]) ? 0 : 1;
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + cost
                );
            }

            (previous, current) = (current, previous);
        }

        return previous[b.Length];
    }

    /// <summary>The word-level edit distance between two word sequences.</summary>
    public static int WordDistance(IReadOnlyList<string> a, IReadOnlyList<string> b) =>
        Levenshtein<string>([.. a], [.. b]);
}

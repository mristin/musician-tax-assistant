using System.Globalization;
using System.Text;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Templates;

/// <summary>
/// The layout fingerprint of a document (DESIGN.md §7.7.1): the hashes of the distinct
/// words of page 1 that contain letters and no digits (labels, the issuer's name and
/// address: what a house style repeats), and a 64-bit difference hash of where the words
/// lie on page 1.
/// </summary>
public sealed record Fingerprint(IReadOnlyList<ulong> Words, ulong LayoutHash)
{
    /// <summary>Hexadecimal form, for storage.</summary>
    public string Encode() =>
        string.Join("", Words.Select(h => h.ToString("x16", CultureInfo.InvariantCulture)))
        + ":"
        + LayoutHash.ToString("x16", CultureInfo.InvariantCulture);

    public static Fingerprint Decode(string text)
    {
        var parts = text.Split(':');
        var hashes = new List<ulong>();
        for (var i = 0; i + 16 <= parts[0].Length; i += 16)
        {
            hashes.Add(
                ulong.Parse(
                    parts[0].AsSpan(i, 16),
                    NumberStyles.HexNumber,
                    CultureInfo.InvariantCulture
                )
            );
        }

        return new Fingerprint(
            hashes,
            ulong.Parse(parts[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
        );
    }
}

/// <summary>
/// Word weights from document frequencies over a collection of documents (the user's
/// store, or one split): log(N / df), and 0 for words seen in one document only, which
/// are content (names, items) and can never match.
/// </summary>
public sealed class WordWeights
{
    private readonly Dictionary<ulong, int> _df = [];
    private readonly int _documents;

    public WordWeights(IEnumerable<Fingerprint> fingerprints)
    {
        foreach (var f in fingerprints)
        {
            _documents++;
            foreach (var w in f.Words)
            {
                _df[w] = _df.GetValueOrDefault(w) + 1;
            }
        }
    }

    public double Of(ulong word)
    {
        var df = _df.GetValueOrDefault(word);
        return df < 2 ? 0 : Math.Log((double)_documents / df);
    }
}

public static class Fingerprints
{
    /// <summary>Weight of the text similarity; the layout hash has the rest (chosen on validation, §7.7.1).</summary>
    public const double TextWeight = 0.8;

    public static Fingerprint Of(IngestedDocument doc)
    {
        var mask = GraphBuilder.NodeMask(doc.Words);
        var words = new SortedSet<ulong>();
        var grid = new double[8, 9];
        for (var i = 0; i < doc.Words.Count; i++)
        {
            var w = doc.Words[i];
            if (w.Page != 1 || !mask[i])
            {
                continue;
            }

            var b = w.Box;
            var cy = Math.Clamp((b.Y0 + b.Y1) / 2, 0, 0.999999);
            var cx = Math.Clamp((b.X0 + b.X1) / 2, 0, 0.999999);
            grid[(int)(cy * 8), (int)(cx * 9)] += Math.Max(0, b.Width) * Math.Max(0, b.Y1 - b.Y0);
            var text = TextNormalizer.Fold(w.Text);
            if (text.Length < 2 || text.Any(char.IsDigit) || !text.Any(char.IsLetter))
            {
                continue;
            }

            words.Add(Fnv(text));
        }

        ulong layout = 0;
        var bit = 0;
        for (var r = 0; r < 8; r++)
        {
            for (var c = 0; c < 8; c++)
            {
                if (grid[r, c] > grid[r, c + 1])
                {
                    layout |= 1UL << bit;
                }

                bit++;
            }
        }

        return new Fingerprint([.. words], layout);
    }

    /// <summary>Similarity in [0, 1]: weighted Jaccard of the words, and agreement of the layout bits.</summary>
    public static double Similarity(Fingerprint a, Fingerprint b, WordWeights weights)
    {
        double both = 0;
        double either = 0;
        int i = 0,
            j = 0;
        while (i < a.Words.Count || j < b.Words.Count)
        {
            if (j >= b.Words.Count || (i < a.Words.Count && a.Words[i] < b.Words[j]))
            {
                either += weights.Of(a.Words[i++]);
            }
            else if (i >= a.Words.Count || b.Words[j] < a.Words[i])
            {
                either += weights.Of(b.Words[j++]);
            }
            else
            {
                var w = weights.Of(a.Words[i]);
                both += w;
                either += w;
                i++;
                j++;
            }
        }

        var text = either == 0 ? 0 : both / either;
        var layout = 1 - (ulong.PopCount(a.LayoutHash ^ b.LayoutHash) / 64.0);
        return (TextWeight * text) + ((1 - TextWeight) * layout);
    }

    /// <summary>
    /// Single-linkage clusters at <paramref name="threshold"/>: each document gets the index
    /// of the first document of its cluster (deterministic for a given order).
    /// </summary>
    public static int[] Cluster(IReadOnlyList<Fingerprint> fingerprints, double threshold)
    {
        var weights = new WordWeights(fingerprints);
        var parent = Enumerable.Range(0, fingerprints.Count).ToArray();
        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        for (var i = 0; i < fingerprints.Count; i++)
        {
            for (var j = i + 1; j < fingerprints.Count; j++)
            {
                if (Similarity(fingerprints[i], fingerprints[j], weights) >= threshold)
                {
                    var (a, b) = (Find(i), Find(j));
                    if (a != b)
                    {
                        parent[Math.Max(a, b)] = Math.Min(a, b);
                    }
                }
            }
        }

        return [.. Enumerable.Range(0, fingerprints.Count).Select(Find)];
    }

    internal static ulong Fnv(string s)
    {
        var h = 0xcbf29ce484222325UL;
        foreach (var b in Encoding.UTF8.GetBytes(s))
        {
            h = (h ^ b) * 0x100000001b3UL;
        }

        return h;
    }
}

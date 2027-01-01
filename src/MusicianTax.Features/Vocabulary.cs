using System.Security.Cryptography;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Features;

/// <summary>Settings of the text features (DESIGN.md §7.4.3).</summary>
public sealed record TextFeatureSettings
{
    public int MinDocumentFrequency { get; init; } = 3;

    public int MaxTermsPerBlock { get; init; } = 65_536;

    public int CharNgramMin { get; init; } = 3;

    public int CharNgramMax { get; init; } = 5;
}

/// <summary>
/// The vocabularies and IDF weights of the text features, built on <c>train</c> only and
/// shipped with the model, so training and run time compute identical inputs.
/// </summary>
public sealed record Vocabulary
{
    public const string CurrentVersion = "1";

    public string Version { get; init; } = CurrentVersion;

    public required TextFeatureSettings Settings { get; init; }

    /// <summary>Number of training documents the IDF comes from.</summary>
    public required int Documents { get; init; }

    /// <summary>Word unigrams and bigrams (<c>a b</c>), by decreasing document frequency.</summary>
    public required IReadOnlyList<string> WordTerms { get; init; }

    public required IReadOnlyList<int> WordDf { get; init; }

    /// <summary>Character n-grams inside words, with <c>&lt;</c> and <c>&gt;</c> as word boundaries.</summary>
    public required IReadOnlyList<string> CharTerms { get; init; }

    public required IReadOnlyList<int> CharDf { get; init; }

    /// <summary>Size of the text vector (word block, then char block).</summary>
    public int Dimension => WordTerms.Count + CharTerms.Count;

    /// <summary>SHA-256 of the terms and frequencies; models record the vocabulary they were trained with.</summary>
    public string Hash()
    {
        var sb = new StringBuilder();
        sb.Append(Version).Append('\n').Append(Documents).Append('\n');
        for (var i = 0; i < WordTerms.Count; i++)
        {
            sb.Append(WordTerms[i]).Append('\t').Append(WordDf[i]).Append('\n');
        }

        sb.Append("--\n");
        for (var i = 0; i < CharTerms.Count; i++)
        {
            sb.Append(CharTerms[i]).Append('\t').Append(CharDf[i]).Append('\n');
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }

    /// <summary>Build from the normalized texts of the training documents.</summary>
    public static Vocabulary Build(IEnumerable<NormalizedText> texts, TextFeatureSettings settings)
    {
        var wordDf = new Dictionary<string, int>(StringComparer.Ordinal);
        var charDf = new Dictionary<string, int>(StringComparer.Ordinal);
        var n = 0;
        foreach (var t in texts)
        {
            n++;
            foreach (var term in TextTerms.WordTerms(t).Distinct(StringComparer.Ordinal))
            {
                wordDf[term] = wordDf.GetValueOrDefault(term) + 1;
            }

            foreach (var term in TextTerms.CharTerms(t, settings).Distinct(StringComparer.Ordinal))
            {
                charDf[term] = charDf.GetValueOrDefault(term) + 1;
            }
        }

        static (List<string>, List<int>) Select(Dictionary<string, int> df, TextFeatureSettings s)
        {
            var kept = df.Where(kv => kv.Value >= s.MinDocumentFrequency)
                .OrderByDescending(kv => kv.Value)
                .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                .Take(s.MaxTermsPerBlock)
                .ToList();
            return ([.. kept.Select(kv => kv.Key)], [.. kept.Select(kv => kv.Value)]);
        }

        var (wt, wd) = Select(wordDf, settings);
        var (ct, cd) = Select(charDf, settings);
        return new Vocabulary
        {
            Settings = settings,
            Documents = n,
            WordTerms = wt,
            WordDf = wd,
            CharTerms = ct,
            CharDf = cd,
        };
    }

    public static Vocabulary Load(string path) => Json.Read<Vocabulary>(path);
}

/// <summary>The terms of a normalized text.</summary>
public static class TextTerms
{
    /// <summary>Unigrams and bigrams of the tokens in reading order.</summary>
    public static IEnumerable<string> WordTerms(NormalizedText text)
    {
        var tokens = text.Tokens;
        for (var i = 0; i < tokens.Count; i++)
        {
            yield return tokens[i].Text;
            if (i + 1 < tokens.Count)
            {
                yield return tokens[i].Text + " " + tokens[i + 1].Text;
            }
        }
    }

    /// <summary>Character n-grams inside ordinary words, with boundary marks.</summary>
    public static IEnumerable<string> CharTerms(NormalizedText text, TextFeatureSettings settings)
    {
        foreach (var token in text.Tokens)
        {
            if (token.Kind != TokenKind.Word)
            {
                continue;
            }

            var w = "<" + token.Text + ">";
            for (var n = settings.CharNgramMin; n <= settings.CharNgramMax; n++)
            {
                for (var i = 0; i + n <= w.Length; i++)
                {
                    yield return w.Substring(i, n);
                }
            }
        }
    }
}

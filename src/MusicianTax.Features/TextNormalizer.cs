using System.Globalization;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Features;

/// <summary>What a token of the normalized text stands for.</summary>
public enum TokenKind
{
    /// <summary>An ordinary word.</summary>
    Word,

    /// <summary>A mention of the user's name (<c>⟨self⟩</c>).</summary>
    SelfName,

    /// <summary>The user's IBAN (<c>⟨self_iban⟩</c>).</summary>
    SelfIban,

    /// <summary>The user's VAT ID or tax number (<c>⟨self_taxid⟩</c>).</summary>
    SelfTaxId,
}

/// <summary>A token of the normalized text and the ingested words it comes from.</summary>
/// <param name="Text">Normalized text (lower case, digits as <c>0</c>) or a placeholder.</param>
/// <param name="Kind">Ordinary word or profile mention.</param>
/// <param name="FirstWord">Index of the first ingested word.</param>
/// <param name="WordCount">Number of ingested words it covers.</param>
public sealed record NormToken(string Text, TokenKind Kind, int FirstWord, int WordCount);

/// <summary>The normalized text of a document (DESIGN.md §7.4.2).</summary>
/// <param name="Tokens">Tokens in reading order.</param>
/// <param name="Words">The ingested words (or the words built from e-invoice fields).</param>
/// <param name="HasProfile">Whether a non-empty profile was given.</param>
public sealed record NormalizedText(
    IReadOnlyList<NormToken> Tokens,
    IReadOnlyList<IngestedWord> Words,
    bool HasProfile
);

/// <summary>Turns ingested words into the tokens text features are computed from.</summary>
public static class TextNormalizer
{
    public const string SelfName = "⟨self⟩";
    public const string SelfIban = "⟨self_iban⟩";
    public const string SelfTaxId = "⟨self_taxid⟩";

    /// <summary>Normalize the words of <paramref name="doc"/>; XML-only e-invoices get words from their fields.</summary>
    public static NormalizedText Normalize(IngestedDocument doc, UserProfile? profile)
    {
        var words = doc.Words.Count == 0 && doc.EInvoice is { } e ? WordsOf(e.Fields) : doc.Words;
        var hasProfile =
            profile is not null
            && (
                profile.Names.Count
                + profile.Ibans.Count
                + profile.VatIds.Count
                + profile.TaxNumbers.Count
            ) > 0;
        var keep = MarkerMask(words);
        var norm = words.Select(w => Fold(w.Text)).ToArray();
        var compact = words.Select(w => Compact(w.Text)).ToArray();
        var patterns = hasProfile ? Patterns(profile!) : [];
        var tokens = new List<NormToken>();
        for (var i = 0; i < words.Count; )
        {
            if (!keep[i])
            {
                i++;
                continue;
            }

            var match = Match(patterns, norm, compact, keep, i);
            if (match is { } m)
            {
                tokens.Add(new NormToken(Placeholder(m.Kind), m.Kind, i, m.Length));
                i += m.Length;
                continue;
            }

            var text = MaskDigits(norm[i]);
            if (text.Length > 0)
            {
                tokens.Add(new NormToken(text, TokenKind.Word, i, 1));
            }

            i++;
        }

        return new NormalizedText(tokens, words, hasProfile);
    }

    /// <summary>NFKC, lower case (invariant), trimmed of surrounding punctuation that carries no meaning.</summary>
    public static string Fold(string text)
    {
        var s = UnicodeNormalizer.ToNfkc(text).ToLowerInvariant();
        return s.Trim(
            '"',
            '\'',
            '(',
            ')',
            '[',
            ']',
            '{',
            '}',
            ',',
            ';',
            '„',
            '“',
            '”',
            '‚',
            '‘',
            '’',
            '«',
            '»'
        );
    }

    /// <summary>Every decimal digit becomes <c>0</c>.</summary>
    public static string MaskDigits(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            sb.Append(char.IsDigit(c) ? '0' : c);
        }

        return sb.ToString();
    }

    private static string Compact(string text) =>
        new([
            .. UnicodeNormalizer
                .ToNfkc(text)
                .Where(char.IsLetterOrDigit)
                .Select(char.ToUpperInvariant),
        ]);

    private static string Placeholder(TokenKind kind) =>
        kind switch
        {
            TokenKind.SelfName => SelfName,
            TokenKind.SelfIban => SelfIban,
            _ => SelfTaxId,
        };

    /// <summary>
    /// False for words that only synthetic documents carry: the marker "MUSTER ·
    /// SYNTHETISCH", the note "synthetisches Muster ohne Rechtswirkung" and the "(fiktiv)"
    /// suffix of fictional institutions. Real documents do not have them, so the model must
    /// not learn from them (some are specific to a class).
    /// </summary>
    public static bool[] MarkerMask(IReadOnlyList<IngestedWord> words)
    {
        var keep = Enumerable.Repeat(true, words.Count).ToArray();
        var fold = words.Select(w => Fold(w.Text).TrimEnd('.', ':')).ToArray();
        for (var i = 0; i < words.Count; i++)
        {
            if (fold[i] == "fiktiv")
            {
                keep[i] = false;
                continue;
            }

            // OCR may join or misread the separator ("MUSTER·SYNTHETISCH", "MUSTER - SYNTHETISCH").
            if (!fold[i].Contains("synthetisch", StringComparison.Ordinal))
            {
                continue;
            }

            keep[i] = false;
            for (var j = i - 1; j >= Math.Max(0, i - 2); j--)
            {
                if (fold[j].Length <= 1 || fold[j].StartsWith("muster", StringComparison.Ordinal))
                {
                    keep[j] = false;
                }
                else
                {
                    break;
                }
            }

            string[] tail = ["muster", "ohne", "rechtswirkung"];
            for (
                var k = 0;
                k < tail.Length && i + 1 + k < words.Count && fold[i + 1 + k] == tail[k];
                k++
            )
            {
                keep[i + 1 + k] = false;
            }
        }

        return keep;
    }

    private sealed record Pattern(TokenKind Kind, string[]? Words, string? Compact);

    private static List<Pattern> Patterns(UserProfile profile)
    {
        var list = new List<Pattern>();
        foreach (var name in profile.Names.Where(n => n.Trim().Length > 0))
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(Fold)
                .ToArray();
            list.Add(new Pattern(TokenKind.SelfName, parts, null));
        }

        foreach (var iban in profile.Ibans)
        {
            list.Add(new Pattern(TokenKind.SelfIban, null, Compact(iban)));
        }

        foreach (var id in profile.VatIds.Concat(profile.TaxNumbers))
        {
            list.Add(new Pattern(TokenKind.SelfTaxId, null, Compact(id)));
        }

        // Longer names first, so "Felix Haas Trio" wins over "Felix Haas".
        return [.. list.OrderByDescending(p => p.Words?.Length ?? 0)];
    }

    private static (TokenKind Kind, int Length)? Match(
        List<Pattern> patterns,
        string[] norm,
        string[] compact,
        bool[] keep,
        int start
    )
    {
        foreach (var p in patterns)
        {
            if (p.Words is { } parts)
            {
                if (start + parts.Length > norm.Length)
                {
                    continue;
                }

                var ok = true;
                for (var k = 0; k < parts.Length && ok; k++)
                {
                    ok = keep[start + k] && norm[start + k] == parts[k];
                }

                if (ok)
                {
                    return (p.Kind, parts.Length);
                }
            }
            else if (
                p.Compact is { Length: > 0 } target
                && compact[start].Length > 0
                && target.StartsWith(compact[start], StringComparison.Ordinal)
            )
            {
                // IBANs are printed in groups of four: join up to 9 words.
                var joined = new StringBuilder();
                for (var k = 0; k < 9 && start + k < compact.Length; k++)
                {
                    joined.Append(compact[start + k]);
                    var s = joined.ToString();
                    if (s == target)
                    {
                        return (p.Kind, k + 1);
                    }

                    if (!target.StartsWith(s, StringComparison.Ordinal))
                    {
                        break;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>Words for an XML-only e-invoice: party names, line descriptions, printed VAT statement.</summary>
    internal static IReadOnlyList<IngestedWord> WordsOf(DocumentFields f)
    {
        var texts = new List<string>();
        void Add(FieldValue<string> v)
        {
            if (v is FieldValue<string>.Present p)
            {
                texts.AddRange(
                    p.Value.Split((char[])[' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
                );
            }
        }

        Add(f.IssuerName);
        Add(f.RecipientName);
        foreach (var line in f.LineItems)
        {
            Add(line.Description);
        }

        Add(f.PrintedVatTreatment);
        var words = new List<IngestedWord>(texts.Count);
        for (var i = 0; i < texts.Count; i++)
        {
            words.Add(
                new IngestedWord
                {
                    Id = string.Create(CultureInfo.InvariantCulture, $"x:w{i}"),
                    Page = 0,
                    Text = texts[i],
                    Box = new BBox(0, 0, 0, 0),
                    Source = TextSource.None,
                    Confidence = 1,
                    Line = "x:l0",
                }
            );
        }

        return words;
    }
}

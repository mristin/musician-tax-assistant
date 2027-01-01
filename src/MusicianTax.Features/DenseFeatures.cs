using System.Text.RegularExpressions;
using MusicianTax.Schema;

namespace MusicianTax.Features;

/// <summary>Layout, structure and profile features of a document (DESIGN.md §7.4.3).</summary>
public static partial class DenseFeatures
{
    /// <summary>Feature names, in the order of <see cref="Compute"/>.</summary>
    public static IReadOnlyList<string> Names { get; } =
    [
        "pages",
        "landscape_share",
        "log_words",
        "words_per_page",
        "ocr_page_share",
        "mean_ocr_confidence",
        "numeric_share",
        "amount_share",
        "date_share",
        "percent_share",
        "currency_share",
        "table_line_share",
        "log_table_lines",
        "valid_iban_count",
        "valid_vat_id_count",
        "bold_share",
        "top_fifth_share",
        "bottom_fifth_share",
        "lines_per_page",
        "words_per_line",
        "english_share",
        "german_share",
        "einvoice",
        "einvoice_380",
        "einvoice_381",
        "einvoice_384",
        "has_profile",
        "self_name",
        "self_first_y",
        "self_first_x",
        "self_letterhead",
        "self_address_window",
        "self_footer",
        "log_self_mentions",
        "self_iban",
        "self_tax_id",
    ];

    private static readonly HashSet<string> English = new(StringComparer.Ordinal)
    {
        "the",
        "and",
        "of",
        "to",
        "for",
        "in",
        "is",
        "you",
        "your",
        "with",
        "on",
        "by",
        "we",
        "this",
        "from",
        "date",
        "total",
        "amount",
        "invoice",
        "please",
        "thank",
        "due",
        "per",
    };

    private static readonly HashSet<string> German = new(StringComparer.Ordinal)
    {
        "der",
        "die",
        "das",
        "und",
        "für",
        "von",
        "mit",
        "zu",
        "den",
        "im",
        "ist",
        "sie",
        "ihr",
        "wir",
        "auf",
        "des",
        "bitte",
        "datum",
        "betrag",
        "rechnung",
        "gesamt",
        "nach",
        "vielen",
    };

    public static float[] Compute(IngestedDocument doc, NormalizedText text)
    {
        var f = new float[Names.Count];
        var words = text.Words;
        var pages = Math.Max(1, doc.Pages.Count);
        var n = Math.Max(1, words.Count);
        int numeric = 0,
            amount = 0,
            date = 0,
            percent = 0,
            currency = 0,
            bold = 0,
            top = 0,
            bottom = 0,
            en = 0,
            de = 0,
            ibans = 0,
            vatIds = 0;
        var pageOne = 0;
        var amountsPerLine = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < words.Count; i++)
        {
            var w = words[i];
            var t = w.Text;
            if (t.Any(char.IsDigit))
            {
                numeric++;
            }

            if (AmountPattern().IsMatch(t))
            {
                amount++;
                amountsPerLine[w.Line] = amountsPerLine.GetValueOrDefault(w.Line) + 1;
            }

            if (DatePattern().IsMatch(t))
            {
                date++;
            }

            if (t.Contains('%', StringComparison.Ordinal))
            {
                percent++;
            }

            var fold = TextNormalizer.Fold(t);
            if (
                fold is "€" or "eur" or "usd" or "chf" or "gbp" or "$" or "£"
                || t.Contains('€', StringComparison.Ordinal)
            )
            {
                currency++;
            }

            if (English.Contains(fold))
            {
                en++;
            }

            if (German.Contains(fold))
            {
                de++;
            }

            if (w.Font is { Bold: true })
            {
                bold++;
            }

            if (w.Page == 1)
            {
                pageOne++;
                if (w.Box.Y1 < 0.2)
                {
                    top++;
                }

                if (w.Box.Y0 > 0.8)
                {
                    bottom++;
                }
            }

            if (
                t.Length == 11
                && t.StartsWith("DE", StringComparison.Ordinal)
                && GermanVatId.IsValid(t)
            )
            {
                vatIds++;
            }

            if (t.Length >= 2 && char.IsAsciiLetterUpper(t[0]) && char.IsAsciiLetterUpper(t[1]))
            {
                var joined = string.Concat(words.Skip(i).Take(9).Select(x => x.Text));
                for (var len = 15; len <= Math.Min(34, joined.Length); len++)
                {
                    if (Iban.IsValid(joined[..len]))
                    {
                        ibans++;
                        break;
                    }
                }
            }
        }

        var lines = Math.Max(1, doc.Lines.Count);
        var tableLines = amountsPerLine.Values.Count(c => c >= 2);
        var ocrPages = doc
            .Pages.Where(p => p.Source == TextSource.Ocr)
            .Select(p => p.Index)
            .ToHashSet();
        var ocrWords = words.Where(w => ocrPages.Contains(w.Page)).ToList();
        var k = 0;
        f[k++] = doc.Pages.Count;
        f[k++] = (float)doc.Pages.Count(p => p.WidthPt > p.HeightPt) / pages;
        f[k++] = (float)Math.Log(1 + words.Count);
        f[k++] = words.Count / (500f * pages);
        f[k++] = (float)ocrPages.Count / pages;
        f[k++] = ocrWords.Count == 0 ? 1 : (float)ocrWords.Average(w => w.Confidence);
        f[k++] = (float)numeric / n;
        f[k++] = (float)amount / n;
        f[k++] = (float)date / n;
        f[k++] = (float)percent / n;
        f[k++] = (float)currency / n;
        f[k++] = (float)tableLines / lines;
        f[k++] = (float)Math.Log(1 + tableLines);
        f[k++] = ibans;
        f[k++] = vatIds;
        f[k++] = (float)bold / n;
        f[k++] = pageOne == 0 ? 0 : (float)top / pageOne;
        f[k++] = pageOne == 0 ? 0 : (float)bottom / pageOne;
        f[k++] = doc.Lines.Count / (100f * pages);
        f[k++] = (float)words.Count / lines;
        f[k++] = (float)en / n;
        f[k++] = (float)de / n;
        var type = doc.EInvoice?.TypeCode;
        f[k++] = doc.EInvoice is null ? 0 : 1;
        f[k++] = type == "380" ? 1 : 0;
        f[k++] = type == "381" ? 1 : 0;
        f[k++] = type == "384" ? 1 : 0;

        // Profile features: where the user's own name appears tells letterhead from address.
        f[k++] = text.HasProfile ? 1 : 0;
        var names = text.Tokens.Where(t => t.Kind == TokenKind.SelfName).ToList();
        var first = names.Select(t => words[t.FirstWord]).Where(w => w.Page == 1).FirstOrDefault();
        f[k++] = names.Count > 0 ? 1 : 0;
        f[k++] = first is null ? 1 : (float)first.Box.Y0;
        f[k++] = first is null ? 1 : (float)first.Box.X0;
        f[k++] = names.Any(t => words[t.FirstWord] is { Page: 1, Box.Y0: < 0.15 }) ? 1 : 0;
        f[k++] = names.Any(t =>
            words[t.FirstWord] is { Page: 1, Box.Y0: >= 0.15 and < 0.35, Box.X0: < 0.55 }
        )
            ? 1
            : 0;
        f[k++] = names.Any(t => words[t.FirstWord].Box.Y0 > 0.85) ? 1 : 0;
        f[k++] = (float)Math.Log(1 + names.Count);
        f[k++] = text.Tokens.Any(t => t.Kind == TokenKind.SelfIban) ? 1 : 0;
        f[k++] = text.Tokens.Any(t => t.Kind == TokenKind.SelfTaxId) ? 1 : 0;
        return k != Names.Count
            ? throw new InvalidOperationException("Feature count mismatch.")
            : f;
    }

    /// <summary>
    /// The number of words that read as an amount of money (the <c>amount_share</c> feature
    /// times the number of words). The out-of-scope rule uses it (D41).
    /// </summary>
    public static int AmountCount(NormalizedText text) =>
        text.Words.Count(w => AmountPattern().IsMatch(w.Text));

    [GeneratedRegex(
        @"^[-−(]?\d{1,3}([.,' ]?\d{3})*[.,]\d{2}[-)]?(€)?$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex AmountPattern();

    [GeneratedRegex(
        @"^(\d{1,2}[./]\d{1,2}[./]\d{2,4}|\d{4}-\d{2}-\d{2})$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex DatePattern();
}

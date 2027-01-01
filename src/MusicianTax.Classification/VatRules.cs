using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Classification;

/// <summary>
/// The printed VAT statement, by ordered patterns over the folded words (DESIGN.md §7.4.6).
/// It reports what the document says, never whether that is legally right.
/// </summary>
public static class VatRules
{
    public const string None = "none";

    /// <summary>Patterns in order of precedence: folded word sequences; a trailing <c>*</c> matches a prefix.</summary>
    private static readonly (string Value, string[][] Patterns)[] Rules =
    [
        (
            "reverse_charge",
            [
                ["steuerschuldnerschaft", "des", "leistungsempfängers"],
                ["reverse", "charge*"],
                ["§", "13b*"],
                ["§13b*"],
            ]
        ),
        (
            "small_business_no_vat",
            [
                ["§", "19", "ustg*"],
                ["§19", "ustg*"],
                ["kleinunternehmer*"],
                ["small", "business*"],
            ]
        ),
        (
            "exempt_teaching",
            [
                ["§", "4", "nr.", "21*"],
                ["§", "4", "no.", "21*"],
                ["§4", "nr.", "21*"],
                ["§", "4", "nr.21*"],
            ]
        ),
        (
            "exempt_cultural",
            [
                ["§", "4", "nr.", "20*"],
                ["§", "4", "no.", "20*"],
                ["§4", "nr.", "20*"],
                ["§", "4", "nr.20*"],
            ]
        ),
        (
            "exempt_rent",
            [
                ["§", "4", "nr.", "12*"],
                ["§", "4", "no.", "12*"],
                ["§4", "nr.", "12*"],
                ["§", "4", "nr.12*"],
            ]
        ),
        (
            "insurance_tax",
            [
                ["versicherungsteuer*"],
                ["versicherungssteuer*"],
                ["insurance", "tax*"],
            ]
        ),
    ];

    /// <summary>The statement and the IDs of the words that show it.</summary>
    public static VatTreatmentResult Detect(IReadOnlyList<IngestedWord> words)
    {
        var fold = words.Select(w => TextNormalizer.Fold(w.Text)).ToArray();
        var keep = TextNormalizer.MarkerMask(words);
        foreach (var (value, patterns) in Rules)
        {
            for (var i = 0; i < fold.Length; i++)
            {
                foreach (var p in patterns)
                {
                    if (Matches(fold, keep, i, p))
                    {
                        return new VatTreatmentResult(
                            value,
                            [.. words.Skip(i).Take(p.Length).Select(w => w.Id)]
                        );
                    }
                }
            }
        }

        return new VatTreatmentResult(None, []);
    }

    private static bool Matches(string[] fold, bool[] keep, int start, string[] pattern)
    {
        if (start + pattern.Length > fold.Length)
        {
            return false;
        }

        for (var k = 0; k < pattern.Length; k++)
        {
            var w = fold[start + k].TrimEnd('.', ',', ':', ';', ')');
            var p = pattern[k];
            if (!keep[start + k])
            {
                return false;
            }

            var ok = p.EndsWith('*')
                ? w.StartsWith(p[..^1].TrimEnd('.'), StringComparison.Ordinal)
                : w == p.TrimEnd('.');
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }
}

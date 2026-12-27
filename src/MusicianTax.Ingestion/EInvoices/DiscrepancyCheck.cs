using System.Globalization;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Ingestion.EInvoices;

/// <summary>
/// Compares the key values of an embedded e-invoice with the visible text of its PDF
/// (DESIGN.md §7.3.4). A value that the PDF does not show in any usual format is recorded;
/// which source is right is decided later, not here.
/// </summary>
public static class DiscrepancyCheck
{
    public const string NotInText = "einvoice_value_not_in_text";

    private static readonly string[] GermanMonths =
    [
        "Januar",
        "Februar",
        "März",
        "April",
        "Mai",
        "Juni",
        "Juli",
        "August",
        "September",
        "Oktober",
        "November",
        "Dezember",
    ];

    private static readonly string[] EnglishMonths =
    [
        "January",
        "February",
        "March",
        "April",
        "May",
        "June",
        "July",
        "August",
        "September",
        "October",
        "November",
        "December",
    ];

    public static IReadOnlyList<Discrepancy> Check(
        EInvoice invoice,
        IReadOnlyList<IngestedWord> words
    )
    {
        var text = Squash(string.Concat(words.Select(w => w.Text)));
        var result = new List<Discrepancy>();
        if (
            invoice.Fields.GrossTotal is FieldValue<Money>.Present g
            && !AmountForms(g.Value).Any(f => text.Contains(f, StringComparison.Ordinal))
        )
        {
            result.Add(
                new Discrepancy(
                    NotInText,
                    "gross_total",
                    $"{g.VisibleText} not found in the PDF text"
                )
            );
        }

        if (
            invoice.Fields.DocumentNumber is FieldValue<string>.Present n
            && !text.Contains(Squash(n.Value), StringComparison.Ordinal)
        )
        {
            result.Add(
                new Discrepancy(
                    NotInText,
                    "document_number",
                    $"{n.Value} not found in the PDF text"
                )
            );
        }

        if (
            invoice.Fields.DocumentDate is FieldValue<DateOnly>.Present d
            && !DateForms(d.Value).Any(f => text.Contains(f, StringComparison.Ordinal))
        )
        {
            result.Add(
                new Discrepancy(
                    NotInText,
                    "document_date",
                    $"{d.VisibleText} not found in the PDF text"
                )
            );
        }

        return result;
    }

    /// <summary>Remove whitespace and fold case, so line breaks and spacing do not matter.</summary>
    internal static string Squash(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s.Normalize(NormalizationForm.FormC))
        {
            if (!char.IsWhiteSpace(c))
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        return sb.ToString();
    }

    /// <summary>The ways an amount is usually printed (German and English grouping), without sign.</summary>
    internal static IEnumerable<string> AmountForms(Money m)
    {
        var abs = Math.Abs(m.ToDecimal());
        var digits = m.Currency.Exponent;
        var en = abs.ToString("N" + digits, CultureInfo.InvariantCulture);
        var plain = abs.ToString("F" + digits, CultureInfo.InvariantCulture);
        var de = en.Replace(",", "\u0001", StringComparison.Ordinal)
            .Replace(".", ",", StringComparison.Ordinal)
            .Replace("\u0001", ".", StringComparison.Ordinal);
        return new[]
        {
            en,
            plain,
            de,
            plain.Replace(".", ",", StringComparison.Ordinal),
            de.Replace(".", "'", StringComparison.Ordinal),
            en.Replace(",", "'", StringComparison.Ordinal),
            de.Replace(".", "\u202F", StringComparison.Ordinal),
            de.Replace(".", " ", StringComparison.Ordinal),
        }
            .Select(Squash)
            .Distinct();
    }

    /// <summary>The ways a date is usually printed.</summary>
    internal static IEnumerable<string> DateForms(DateOnly d)
    {
        var inv = CultureInfo.InvariantCulture;
        var de = GermanMonths[d.Month - 1];
        var en = EnglishMonths[d.Month - 1];
        return new[]
        {
            d.ToString("dd.MM.yyyy", inv),
            d.ToString("d.M.yyyy", inv),
            d.ToString("dd.MM.yy", inv),
            d.ToString("yyyy-MM-dd", inv),
            d.ToString("dd/MM/yyyy", inv),
            d.ToString("MM/dd/yyyy", inv),
            d.ToString("d/M/yyyy", inv),
            d.ToString("dd-MM-yyyy", inv),
            $"{d.Day}. {de} {d.Year}",
            $"{d.Day:00}. {de} {d.Year}",
            $"{d.Day}. {de[..3]}. {d.Year}",
            $"{d.Day} {en} {d.Year}",
            $"{en} {d.Day}, {d.Year}",
            $"{d.Day} {en[..3]} {d.Year}",
            $"{en[..3]} {d.Day}, {d.Year}",
        }
            .Select(Squash)
            .Distinct();
    }
}

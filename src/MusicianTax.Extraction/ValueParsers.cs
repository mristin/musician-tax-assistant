using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>
/// Parses printed values into typed values (DESIGN.md §7.5.5). Every parser takes the
/// visible text of an entity and returns nothing when the text is not of its type; none
/// of them guesses a value that is not printed.
/// </summary>
public static partial class ValueParsers
{
    private static readonly string[] GermanMonths =
    [
        "januar",
        "februar",
        "märz",
        "april",
        "mai",
        "juni",
        "juli",
        "august",
        "september",
        "oktober",
        "november",
        "dezember",
    ];

    private static readonly string[] EnglishMonths =
    [
        "january",
        "february",
        "march",
        "april",
        "may",
        "june",
        "july",
        "august",
        "september",
        "october",
        "november",
        "december",
    ];

    private static readonly (string Text, string Code)[] CurrencyMarks =
    [
        ("EUR", "EUR"),
        ("USD", "USD"),
        ("GBP", "GBP"),
        ("CHF", "CHF"),
        ("JPY", "JPY"),
        ("€", "EUR"),
        ("$", "USD"),
        ("£", "GBP"),
        ("¥", "JPY"),
    ];

    /// <summary>Joins runs of whitespace to one space and trims.</summary>
    public static string Squash(string text) => Whitespace().Replace(text, " ").Trim();

    /// <summary>The currency printed in a text (symbol or ISO code), if any.</summary>
    public static Currency? CurrencyOf(string text)
    {
        foreach (var (mark, code) in CurrencyMarks)
        {
            if (text.Contains(mark, StringComparison.Ordinal))
            {
                return Currency.FromCode(code);
            }
        }

        return null;
    }

    /// <summary>
    /// An amount: German or English separators, grouping by dots, commas or spaces, a
    /// leading or trailing minus or parentheses for negative values, and an optional
    /// currency symbol or code. Without a printed currency, <paramref name="fallback"/>
    /// is used. Returns null if the text is not an amount or has more decimals than the
    /// currency allows.
    /// </summary>
    public static Money? Amount(string text, Currency fallback)
    {
        var s = Squash(text);
        var currency = CurrencyOf(s) ?? fallback;
        foreach (var (mark, _) in CurrencyMarks)
        {
            s = s.Replace(mark, " ", StringComparison.Ordinal);
        }

        s = s.Replace('−', '-').Replace('–', '-').Trim();
        var negative = false;
        if (s.StartsWith('(') && s.EndsWith(')'))
        {
            negative = true;
            s = s[1..^1].Trim();
        }

        if (s.StartsWith('-'))
        {
            negative = !negative;
            s = s[1..].Trim();
        }
        else if (s.StartsWith('+'))
        {
            s = s[1..].Trim();
        }

        if (s.EndsWith('-'))
        {
            negative = !negative;
            s = s[..^1].Trim();
        }

        var number = ParseNumber(s, currency.Exponent);
        if (number is null)
        {
            return null;
        }

        var value = negative ? -number.Value : number.Value;
        var scaled = value * Pow10(currency.Exponent);
        if (scaled != decimal.Truncate(scaled) || Math.Abs(scaled) > long.MaxValue / 2)
        {
            return null;
        }

        return new Money((long)scaled, currency);
    }

    /// <summary>
    /// A plain decimal number with German or English separators (quantities, unit
    /// prices). Units after the number ("Stk.", "h", "x") are ignored.
    /// </summary>
    public static decimal? Number(string text)
    {
        var s = Squash(text);
        foreach (var (mark, _) in CurrencyMarks)
        {
            s = s.Replace(mark, " ", StringComparison.Ordinal);
        }

        s = s.Trim();
        var m = LeadingNumber().Match(s);
        if (!m.Success)
        {
            return null;
        }

        var rest = s[m.Length..].Trim();
        if (rest.Length > 0 && !UnitWord().IsMatch(rest))
        {
            return null;
        }

        var negative = m.Groups["sign"].Value == "-";
        var n = ParseNumber(m.Groups["num"].Value, exponent: 4);
        return n is null ? null
            : negative ? -n
            : n;
    }

    /// <summary>A rate such as "19 %", "7%", "19,0 %" as a fraction (0.19).</summary>
    public static decimal? Rate(string text)
    {
        var s = Squash(text).Replace(" ", "", StringComparison.Ordinal);
        if (!s.EndsWith('%'))
        {
            return null;
        }

        var n = ParseNumber(s[..^1], exponent: 3);
        return n is null or < 0 or > 100 ? null : n / 100m;
    }

    /// <summary>
    /// The dates a text can mean: none, one, or two when day and month can be swapped
    /// (03/04/2026 printed British or American).
    /// </summary>
    public static IReadOnlyList<DateOnly> Dates(string text)
    {
        var s = Squash(text).TrimEnd('.', ',', ';', ':').ToLowerInvariant();
        var m = GermanNumericDate().Match(s);
        if (m.Success)
        {
            var year = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture);
            if (year < 100)
            {
                year += 2000;
            }

            return Date(year, m.Groups["m"].Value, m.Groups["d"].Value);
        }

        m = IsoDate().Match(s);
        if (m.Success)
        {
            return Date(
                int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture),
                m.Groups["m"].Value,
                m.Groups["d"].Value
            );
        }

        m = SlashDate().Match(s);
        if (m.Success)
        {
            var year = int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture);
            var a = int.Parse(m.Groups["a"].Value, CultureInfo.InvariantCulture);
            var b = int.Parse(m.Groups["b"].Value, CultureInfo.InvariantCulture);
            var result = new List<DateOnly>();
            if (Valid(year, b, a) is { } dmy)
            {
                result.Add(dmy);
            }

            if (a != b && Valid(year, a, b) is { } mdy)
            {
                result.Add(mdy);
            }

            return result;
        }

        m = GermanLongDate().Match(s);
        if (m.Success)
        {
            var month = MonthIndex(m.Groups["mon"].Value, GermanMonths);
            if (month > 0)
            {
                return
                    Valid(
                        int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture),
                        month,
                        int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture)
                    )
                        is { } d
                    ? [d]
                    : [];
            }
        }

        m = EnglishLongDate().Match(s);
        if (m.Success)
        {
            var month = MonthIndex(m.Groups["mon"].Value, EnglishMonths);
            if (month > 0)
            {
                return
                    Valid(
                        int.Parse(m.Groups["y"].Value, CultureInfo.InvariantCulture),
                        month,
                        int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture)
                    )
                        is { } d
                    ? [d]
                    : [];
            }
        }

        return [];
    }

    /// <summary>An IBAN with a valid checksum, compact and upper case.</summary>
    public static string? IbanOf(string text)
    {
        var s = Compact(StripPrefix(text, "iban"));
        return s.Length is >= 15 and <= 34 && Schema.Iban.IsValid(s) ? s : null;
    }

    /// <summary>A VAT ID, compact; German IDs must have a valid check digit.</summary>
    public static string? VatIdOf(string text)
    {
        var s = Compact(StripPrefix(StripPrefix(text, "ust-idnr"), "vat id"));
        if (!VatIdShape().IsMatch(s))
        {
            return null;
        }

        return s.StartsWith("DE", StringComparison.Ordinal) && !GermanVatId.IsValid(s) ? null : s;
    }

    /// <summary>A German tax number as printed ("44/358/70337", "144/815/08151").</summary>
    public static string? TaxNumberOf(string text)
    {
        var s = Squash(text).Replace(" ", "", StringComparison.Ordinal);
        return TaxNumberShape().IsMatch(s) ? s : null;
    }

    /// <summary>A text value: whitespace joined, surrounding separators removed; null if empty.</summary>
    public static string? TextOf(string text)
    {
        var s = Squash(text).Trim(':', ',', ';', '|');
        return s.Length == 0 ? null : s;
    }

    private static decimal? ParseNumber(string s, int exponent)
    {
        s = s.Trim();
        if (s.Length == 0)
        {
            return null;
        }

        // Spaces between digit groups ("1 234,56").
        s = SpaceGroup().Replace(s, "$1$2");
        if (!NumberShape().IsMatch(s))
        {
            return null;
        }

        var lastComma = s.LastIndexOf(',');
        var lastDot = s.LastIndexOf('.');
        char? decimalSep = null;
        if (lastComma >= 0 && lastDot >= 0)
        {
            decimalSep = lastComma > lastDot ? ',' : '.';
        }
        else if (lastComma >= 0 || lastDot >= 0)
        {
            var sep = lastComma >= 0 ? ',' : '.';
            var last = Math.Max(lastComma, lastDot);
            var after = s.Length - last - 1;
            var count = s.Count(c => c == sep);
            // One separator followed by other than three digits is a decimal point;
            // "1,234" is grouping unless the currency has three decimals.
            if (count == 1 && (after != 3 || exponent == 3))
            {
                decimalSep = sep;
            }
        }

        var sb = new StringBuilder();
        foreach (var c in s)
        {
            if (char.IsAsciiDigit(c))
            {
                sb.Append(c);
            }
            else if (c == decimalSep)
            {
                sb.Append('.');
            }
            else if (c is ',' or '.' or '\'')
            {
                // grouping
            }
            else
            {
                return null;
            }
        }

        var str = sb.ToString();
        if (str.Length == 0 || str == ".")
        {
            return null;
        }

        // Grouping must be in threes.
        if (decimalSep is not null || s.Any(c => c is ',' or '.' or '\''))
        {
            var integerPart = decimalSep is { } d ? s[..s.LastIndexOf(d)] : s;
            var groups = integerPart.Split([',', '.', '\''], StringSplitOptions.None);
            if (
                groups.Length > 1
                && (
                    groups[0].Length is 0 or > 3
                    || (groups[0].StartsWith('0') && groups[0].Length > 1)
                    || (groups[0] == "0" && decimalSep is null)
                    || groups.Skip(1).Any(g => g.Length != 3)
                )
            )
            {
                return null;
            }
        }

        return decimal.TryParse(
            str,
            NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out var value
        )
            ? value
            : null;
    }

    private static IReadOnlyList<DateOnly> Date(int year, string month, string day) =>
        Valid(
            year,
            int.Parse(month, CultureInfo.InvariantCulture),
            int.Parse(day, CultureInfo.InvariantCulture)
        )
            is { } d
            ? [d]
            : [];

    private static DateOnly? Valid(int year, int month, int day) =>
        year is >= 1990 and <= 2100
        && month is >= 1 and <= 12
        && day >= 1
        && day <= DateTime.DaysInMonth(year, month)
            ? new DateOnly(year, month, day)
            : null;

    private static int MonthIndex(string name, string[] months)
    {
        var n = name.TrimEnd('.');
        for (var i = 0; i < months.Length; i++)
        {
            if (
                months[i] == n
                || (n.Length >= 3 && months[i].StartsWith(n, StringComparison.Ordinal))
            )
            {
                return i + 1;
            }
        }

        return 0;
    }

    private static decimal Pow10(int e)
    {
        var r = 1m;
        for (var i = 0; i < e; i++)
        {
            r *= 10;
        }

        return r;
    }

    private static string Compact(string text) =>
        new([.. text.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant)]);

    private static string StripPrefix(string text, string prefix)
    {
        var s = Squash(text);
        return s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? s[prefix.Length..] : s;
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"(\d) (\d{3})(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex SpaceGroup();

    [GeneratedRegex(@"^[0-9][0-9.,']*$|^[.,][0-9]+$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberShape();

    [GeneratedRegex(@"^(?<sign>[-+]?)\s*(?<num>[0-9][0-9.,']*)", RegexOptions.CultureInvariant)]
    private static partial Regex LeadingNumber();

    [GeneratedRegex(
        @"^(x|×|stk\.?|stück|std\.?|h|pcs\.?|pc\.?|hrs?\.?|units?|psch\.?|pauschal|nights?|nächte|nacht|tage?|days?)$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase
    )]
    private static partial Regex UnitWord();

    [GeneratedRegex(
        @"^(?<d>\d{1,2})\.(?<m>\d{1,2})\.(?<y>\d{4}|\d{2})$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex GermanNumericDate();

    [GeneratedRegex(@"^(?<y>\d{4})-(?<m>\d{2})-(?<d>\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex IsoDate();

    [GeneratedRegex(@"^(?<a>\d{1,2})/(?<b>\d{1,2})/(?<y>\d{4})$", RegexOptions.CultureInvariant)]
    private static partial Regex SlashDate();

    [GeneratedRegex(
        @"^(?<d>\d{1,2})\.\s?(?<mon>[a-zä]+\.?)\s(?<y>\d{4})$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex GermanLongDate();

    [GeneratedRegex(
        @"^(?<mon>[a-z]+\.?)\s(?<d>\d{1,2}),?\s(?<y>\d{4})$",
        RegexOptions.CultureInvariant
    )]
    private static partial Regex EnglishLongDate();

    [GeneratedRegex(@"^[A-Z]{2}[0-9A-Z]{8,12}$", RegexOptions.CultureInvariant)]
    private static partial Regex VatIdShape();

    [GeneratedRegex(@"^\d{2,3}/\d{3,4}/\d{4,5}$", RegexOptions.CultureInvariant)]
    private static partial Regex TaxNumberShape();
}

using System.Globalization;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Archive;

/// <summary>
/// Names for derived copies (DESIGN.md §7.10.3), such as
/// <c>2026-12-15_Ausgabe_Notenhaus-Lindenberg_273.70-EUR_RE-0042.pdf</c>, valid on Windows,
/// macOS and Linux.
/// </summary>
public static class FileNaming
{
    /// <summary>Most characters in a name, extension included (Windows paths stay short).</summary>
    public const int MaxLength = 120;

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON",
        "PRN",
        "AUX",
        "NUL",
        "COM1",
        "COM2",
        "COM3",
        "COM4",
        "COM5",
        "COM6",
        "COM7",
        "COM8",
        "COM9",
        "LPT1",
        "LPT2",
        "LPT3",
        "LPT4",
        "LPT5",
        "LPT6",
        "LPT7",
        "LPT8",
        "LPT9",
    };

    public static string Kind(string direction, string cls) =>
        direction switch
        {
            "income" => "Einnahme",
            "expense" => "Ausgabe",
            _ => cls switch
            {
                "invoice" => "Rechnung",
                "receipt" => "Beleg",
                "bank_statement" => "Kontoauszug",
                "contract" => "Vertrag",
                "royalty_statement" => "Abrechnung",
                "insurance" => "Versicherung",
                "administrative" => "Bescheid",
                _ => "Dokument",
            },
        };

    /// <summary>The name for a document, before collision handling.</summary>
    public static string For(DocumentFields f, string direction, string cls, string extension)
    {
        var parts = new List<string>();
        parts.Add(
            f.DocumentDate is FieldValue<DateOnly>.Present d
                ? d.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : "undatiert"
        );
        parts.Add(Kind(direction, cls));
        var party =
            direction == "income"
                ? (f.RecipientName as FieldValue<string>.Present)?.Value
                : (f.IssuerName as FieldValue<string>.Present)?.Value;
        if (!string.IsNullOrWhiteSpace(party))
        {
            parts.Add(party);
        }

        if (f.GrossTotal is FieldValue<Money>.Present g)
        {
            parts.Add(
                (Math.Abs(g.Value.Minor) / (decimal)g.Value.Currency.MinorPerMajor).ToString(
                    "0." + new string('0', g.Value.Currency.Exponent),
                    CultureInfo.InvariantCulture
                )
                    + "-"
                    + g.Value.Currency.Code
            );
        }

        if (f.DocumentNumber is FieldValue<string>.Present n)
        {
            parts.Add(n.Value);
        }

        return Sanitize(string.Join("_", parts.Select(Part)), extension);
    }

    private static string Part(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in UnicodeNormalizer.ToNfc(s))
        {
            sb.Append(
                char.IsControl(c)
                || c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' or '_'
                    ? '-'
                : char.IsWhiteSpace(c) ? '-'
                : c
            );
        }

        var collapsed = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "-{2,}", "-");
        return collapsed.Trim('-', '.', ' ');
    }

    /// <summary>NFC (macOS stores NFD), no reserved device names, no trailing dot or space, at most <see cref="MaxLength"/>.</summary>
    public static string Sanitize(string stem, string extension)
    {
        var ext = extension.StartsWith('.') ? extension : "." + extension;
        var s = UnicodeNormalizer.ToNfc(stem).Trim(' ', '.');
        if (s.Length == 0)
        {
            s = "Dokument";
        }

        var device = s.Split('.')[0];
        if (Reserved.Contains(device))
        {
            s = "_" + s;
        }

        var max = MaxLength - ext.Length;
        if (s.Length > max)
        {
            s = s[..max];
            if (char.IsHighSurrogate(s[^1]))
            {
                s = s[..^1];
            }

            s = s.TrimEnd(' ', '.', '-', '_');
        }

        return s + ext;
    }

    /// <summary>The first of <c>name</c>, <c>name_2</c>, <c>name_3</c>, … that <paramref name="taken"/> rejects (case-insensitive).</summary>
    public static string Unique(string name, Func<string, bool> taken)
    {
        if (!taken(name))
        {
            return name;
        }

        var ext = Path.GetExtension(name);
        var stem = name[..^ext.Length];
        for (var i = 2; ; i++)
        {
            var suffix = "_" + i.ToString(CultureInfo.InvariantCulture);
            var candidate = Sanitize(
                stem[..Math.Min(stem.Length, MaxLength - ext.Length - suffix.Length)] + suffix,
                ext
            );
            if (!taken(candidate))
            {
                return candidate;
            }
        }
    }
}

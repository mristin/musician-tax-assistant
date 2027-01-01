using System.Globalization;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>Font family keys that MusicianTax.Rendering bundles.</summary>
public static class FontFamilies
{
    public static readonly IReadOnlyList<string> Proportional =
    [
        "dejavu_sans",
        "dejavu_serif",
        "liberation_sans",
        "liberation_serif",
        "noto_sans",
        "noto_serif",
    ];

    public static readonly IReadOnlyList<string> Monospace = ["dejavu_mono", "liberation_mono"];

    public static IReadOnlyList<string> All { get; } = [.. Proportional, .. Monospace];
}

/// <summary>Builds fictional identities: names, addresses, identifiers, styles.</summary>
public static class Identities
{
    public static readonly IReadOnlyList<string> LogoKinds =
    [
        "circle_initials",
        "bars",
        "wave",
        "square_initials",
        "none",
    ];

    public static string ClassKey(DocumentClass c) =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(c.ToString());

    public static string PersonName(Rng rng) =>
        rng.Pick(Pools.FirstNames) + " " + rng.Pick(Pools.LastNames);

    public static Address Address(Rng rng)
    {
        var (plz, city) = rng.Pick(Pools.Cities);
        var number =
            rng.Between(1, 120).ToString(CultureInfo.InvariantCulture)
            + (rng.Chance(0.15) ? rng.Pick(["a", "b", "c"]) : "");
        return new Address(rng.Pick(Pools.Streets), number, plz, city, "DE");
    }

    public static Address ForeignAddress(Rng rng, string country) =>
        country switch
        {
            "GB" => new Address(
                rng.Pick(["High Street", "Station Road", "Church Lane", "Mill Road"]),
                rng.Between(1, 200).ToString(CultureInfo.InvariantCulture),
                rng.Pick(["EC1A 1BB", "M1 1AE", "BS1 4DJ", "LS1 1UR"]),
                rng.Pick(["London", "Manchester", "Bristol", "Leeds"]),
                "GB"
            ),
            "AT" => new Address(
                rng.Pick(["Mariahilfer Straße", "Landstraßer Hauptstraße", "Getreidegasse"]),
                rng.Between(1, 120).ToString(CultureInfo.InvariantCulture),
                rng.Pick(["1060", "1030", "5020", "8010"]),
                rng.Pick(["Wien", "Salzburg", "Graz"]),
                "AT"
            ),
            "CH" => new Address(
                rng.Pick(["Bahnhofstrasse", "Seestrasse", "Dorfstrasse"]),
                rng.Between(1, 90).ToString(CultureInfo.InvariantCulture),
                rng.Pick(["8001", "3011", "4051", "6003"]),
                rng.Pick(["Zürich", "Bern", "Basel", "Luzern"]),
                "CH"
            ),
            _ => new Address(
                rng.Pick(["Main Street", "Oak Avenue", "Market Street"]),
                rng.Between(1, 900).ToString(CultureInfo.InvariantCulture),
                rng.Pick(["94103", "10001", "60601", "98101"]),
                rng.Pick(["San Francisco", "New York", "Chicago", "Seattle"]),
                "US"
            ),
        };

    public static string Slug(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
        {
            sb.Append(
                c switch
                {
                    'ä' => "ae",
                    'ö' => "oe",
                    'ü' => "ue",
                    'ß' => "ss",
                    'ı' => "i",
                    _ when char.IsAsciiLetterOrDigit(c) => c.ToString(),
                    _ => "-",
                }
            );
        }

        var s = sb.ToString();
        while (s.Contains("--", StringComparison.Ordinal))
        {
            s = s.Replace("--", "-", StringComparison.Ordinal);
        }

        s = s.Trim('-');
        return s.Length > 30 ? s[..30].Trim('-') : s;
    }

    /// <summary>An e-mail address on a reserved domain (RFC 2606/6761).</summary>
    public static string Email(Rng rng, string name, bool person) =>
        (
            person
                ? Slug(name).Replace('-', '.')
                : rng.Pick(["info", "kontakt", "buchhaltung", "rechnung", "service"])
        )
        + "@"
        + Slug(person ? rng.Pick(Pools.LastNames) + "-mail" : name)
        + rng.Pick([".example", ".test", ".example"]);

    public static string Phone(Rng rng) => rng.Pick(Pools.PhonePrefixes) + " " + rng.Digits(3);

    public static BankAccount Account(Rng rng, string holder)
    {
        var code = rng.Pick(Pools.FictionalBankCodes);
        var iban = Iban.BuildGerman(code, rng.Digits(10));
        var bankIdx = Pools.FictionalBankCodes.ToList().IndexOf(code);
        var bankPart = Pools.BankNameParts[bankIdx % Pools.BankNameParts.Count];
        var bankName = bankPart + (bankIdx % 2 == 0 ? " Bank eG" : "-Kreditbank");
        var bic =
            Slug(bankPart)
                .ToUpperInvariant()
                .Replace("-", "", StringComparison.Ordinal)
                .PadRight(4, 'X')[..4]
            + "DE"
            + "F"
            + (char)('A' + bankIdx)
            + "XXX";
        return new BankAccount(iban, bic, bankName, holder);
    }

    public static string VatId(Rng rng) =>
        GermanVatId.Build(rng.Between(1, 9).ToString(CultureInfo.InvariantCulture) + rng.Digits(7));

    /// <summary>A Steuernummer in the 13-digit-like printed form <c>12/345/67890</c> (no checksum).</summary>
    public static string TaxNumber(Rng rng) =>
        rng.Digits(2) + "/" + rng.Digits(3) + "/" + rng.Digits(5);

    /// <summary>A fictional company name that contains no deny-listed brand.</summary>
    public static string CompanyName(Rng rng, string category, bool english)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            string name;
            if (english)
            {
                name =
                    rng.Pick(Pools.EnglishStems)
                    + rng.Pick(Pools.EnglishNouns)
                    + " "
                    + rng.Pick(Pools.EnglishLegalForms);
            }
            else
            {
                var stem = rng.Pick(Pools.NameStems);
                var legal = rng.Pick(Pools.GermanLegalForms);
                name = rng.NextInt(4) switch
                {
                    0 => stem + rng.Pick(Pools.NameSuffixes),
                    1 => CategoryWord(category) + " " + rng.Pick(Pools.LastNames),
                    2 => stem + rng.Pick(Pools.NameSuffixes) + " " + rng.Pick(Pools.LastNames),
                    _ => rng.Pick(Pools.LastNames) + " & " + rng.Pick(Pools.LastNames),
                };
                if (legal.Length > 0)
                {
                    name += " " + legal;
                }
            }

            if (!Pools.IsDenied(name))
            {
                return name;
            }
        }

        throw new InvalidOperationException(
            "Could not build a company name outside the deny-list."
        );
    }

    private static string CategoryWord(string category) =>
        category switch
        {
            "music_shop" => "Musikhaus",
            "instrument_dealer" => "Instrumente",
            "repair_workshop" => "Werkstatt",
            "sheet_music_publisher" => "Musikverlag",
            "software_vendor" => "Software",
            "studio" => "Tonstudio",
            "rehearsal_room" => "Proberäume",
            "travel" => "Reisebüro",
            "hotel" => "Hotel",
            "taxi" => "Taxi",
            "electronics" => "Elektro",
            "print_shop" => "Druckerei",
            "telecom" => "Telekommunikation",
            "fuel_station" => "Tankstelle",
            "office_supplies" => "Bürobedarf",
            "organizer" => "Konzertbüro",
            "booking" => "Agentur",
            "insurer" => "Versicherung",
            "school" => "Musikschule",
            _ => "Firma",
        };

    public static LocaleStyle Locale(Rng rng, string language)
    {
        if (language == "en")
        {
            return new LocaleStyle(
                "en",
                rng.Weighted<DateStyle>([
                    (DateStyle.EnglishLong, 3),
                    (DateStyle.BritishNumeric, 2),
                    (DateStyle.UsNumeric, 1),
                    (DateStyle.Iso, 1),
                ]),
                NumberStyle.English,
                rng.Weighted<CurrencyStyle>([
                    (CurrencyStyle.SymbolBefore, 3),
                    (CurrencyStyle.CodeBefore, 2),
                    (CurrencyStyle.CodeAfter, 1),
                ]),
                rng.Weighted<NegativeStyle>([
                    (NegativeStyle.LeadingMinus, 3),
                    (NegativeStyle.Parentheses, 2),
                ]),
                rng.NextInt(4)
            );
        }

        return new LocaleStyle(
            "de",
            rng.Weighted<DateStyle>([
                (DateStyle.GermanNumeric, 6),
                (DateStyle.GermanShort, 1.5),
                (DateStyle.GermanLong, 1.5),
                (DateStyle.Iso, 1),
            ]),
            rng.Weighted<NumberStyle>([
                (NumberStyle.German, 6),
                (NumberStyle.GermanNoGrouping, 2),
                (NumberStyle.SpaceGrouped, 1),
            ]),
            rng.Weighted<CurrencyStyle>([
                (CurrencyStyle.SymbolAfter, 5),
                (CurrencyStyle.CodeAfter, 2),
                (CurrencyStyle.CodeBefore, 1),
                (CurrencyStyle.None, 1),
            ]),
            rng.Weighted<NegativeStyle>([
                (NegativeStyle.LeadingMinus, 6),
                (NegativeStyle.TrailingMinus, 2),
            ]),
            rng.NextInt(4)
        );
    }

    /// <summary>A house style whose families come from the seen pool only.</summary>
    public static HouseStyle Style(
        Rng rng,
        string language,
        IEnumerable<DocumentClass> classes,
        IReadOnlySet<string> heldOutFamilies,
        bool monospace = false
    )
    {
        var families = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var c in classes)
        {
            var seen = Families.ByClass[c].Where(f => !heldOutFamilies.Contains(f)).ToList();
            families[ClassKey(c)] = rng.Pick(seen);
        }

        var color = rng.Pick([
            "#1f4e79",
            "#7a1f1f",
            "#2e6b3a",
            "#5b3a7a",
            "#8a5a00",
            "#333333",
            "#005f73",
            "#9b2226",
            "#3d405b",
            "#264653",
        ]);
        return new HouseStyle(
            monospace ? rng.Pick(FontFamilies.Monospace) : rng.Pick(FontFamilies.Proportional),
            color,
            rng.Pick(LogoKinds),
            rng.NextInt(1_000_000),
            Locale(rng, language),
            families
        );
    }
}

namespace MusicianTax.Schema;

/// <summary>The role of a party in a musician's year.</summary>
public enum PartyKind
{
    Musician,
    Supplier,
    Organizer,
    Venue,
    BookingAgency,
    Student,
    School,
    RoyaltySociety,
    Insurer,
    SocialInsuranceOffice,
    TaxOffice,
    Bank,
    Subcontractor,
    PrivatePayee,
    StreamingPlatform,
}

/// <summary>A postal address.</summary>
public sealed record Address(
    string Street,
    string HouseNumber,
    string PostalCode,
    string City,
    string CountryCode
);

/// <summary>A bank account.</summary>
public sealed record BankAccount(string Iban, string Bic, string BankName, string HolderName);

/// <summary>How a document renders dates.</summary>
public enum DateStyle
{
    /// <summary><c>15.12.2026</c>.</summary>
    GermanNumeric,

    /// <summary><c>15.12.26</c>.</summary>
    GermanShort,

    /// <summary><c>15. Dezember 2026</c>.</summary>
    GermanLong,

    /// <summary><c>2026-12-15</c>.</summary>
    Iso,

    /// <summary><c>Dec 15, 2026</c>.</summary>
    EnglishLong,

    /// <summary><c>15/12/2026</c>.</summary>
    BritishNumeric,

    /// <summary><c>12/15/2026</c>.</summary>
    UsNumeric,
}

/// <summary>Decimal and thousands separators.</summary>
public enum NumberStyle
{
    /// <summary><c>1.234,56</c>.</summary>
    German,

    /// <summary><c>1234,56</c>.</summary>
    GermanNoGrouping,

    /// <summary><c>1,234.56</c>.</summary>
    English,

    /// <summary><c>1 234,56</c> (with a normal space; a no-break space would split tokens differently).</summary>
    SpaceGrouped,
}

/// <summary>Where the currency is printed.</summary>
public enum CurrencyStyle
{
    /// <summary><c>273,70 €</c>.</summary>
    SymbolAfter,

    /// <summary><c>€273.70</c>.</summary>
    SymbolBefore,

    /// <summary><c>EUR 273,70</c>.</summary>
    CodeBefore,

    /// <summary><c>273,70 EUR</c>.</summary>
    CodeAfter,

    /// <summary>Only the number; the currency is stated elsewhere.</summary>
    None,
}

/// <summary>How negative amounts are printed.</summary>
public enum NegativeStyle
{
    /// <summary><c>-12,00</c>.</summary>
    LeadingMinus,

    /// <summary><c>12,00-</c>.</summary>
    TrailingMinus,

    /// <summary><c>(12.00)</c>.</summary>
    Parentheses,
}

/// <summary>The surface style of a document: language, label vocabulary and formats.</summary>
public sealed record LocaleStyle(
    string Language,
    DateStyle DateStyle,
    NumberStyle NumberStyle,
    CurrencyStyle CurrencyStyle,
    NegativeStyle NegativeStyle,
    int LabelVariant
);

/// <summary>The fixed visual identity of an issuer.</summary>
/// <param name="FontFamily">A key of a bundled font family.</param>
/// <param name="AccentColor">Hex RGB colour, e.g. <c>#1f4e79</c>.</param>
/// <param name="LogoKind">The procedural logo shape.</param>
/// <param name="LogoSeed">The seed of the procedural logo.</param>
/// <param name="Locale">Labels and formats.</param>
/// <param name="Families">The layout family per document class this party issues.</param>
public sealed record HouseStyle(
    string FontFamily,
    string AccentColor,
    string LogoKind,
    int LogoSeed,
    LocaleStyle Locale,
    IReadOnlyDictionary<string, string> Families
);

/// <summary>A natural or legal person that appears on documents.</summary>
public sealed record Party
{
    public string SchemaVersion { get; init; } = SchemaVersions.Party;

    public required string Id { get; init; }

    public required PartyKind Kind { get; init; }

    public required string Name { get; init; }

    /// <summary>The world for world-local parties; null for the shared supplier pool.</summary>
    public string? WorldId { get; init; }

    /// <summary>A sub-category such as <c>music_shop</c> or <c>repair_workshop</c>.</summary>
    public string? Category { get; init; }

    public required Address Address { get; init; }

    public string? Email { get; init; }

    public string? Phone { get; init; }

    public string? Website { get; init; }

    public string? VatId { get; init; }

    public string? TaxNumber { get; init; }

    public BankAccount? Account { get; init; }

    /// <summary>Whether the party states that it charges no VAT (small-business wording).</summary>
    public bool SmallBusiness { get; init; }

    /// <summary>Set for issuers of documents (suppliers, organizers, the musician, …).</summary>
    public HouseStyle? Style { get; init; }

    /// <summary>For held-out tests: whether this supplier belongs to the held-out pool.</summary>
    public bool HeldOut { get; init; }
}

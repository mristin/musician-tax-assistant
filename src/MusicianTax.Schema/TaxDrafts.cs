namespace MusicianTax.Schema;

/// <summary>One position of a tax mapping (DESIGN.md §7.11.1).</summary>
public sealed record TaxPosition(
    string Key,
    string Label,
    string Direction,
    IReadOnlyList<string> Purposes
);

/// <summary>
/// A versioned mapping from document purposes to the positions of a tax draft. It holds no
/// thresholds; totals may only be used once <see cref="Status"/> is <c>reviewed</c>.
/// </summary>
public sealed record TaxMapping
{
    public string SchemaVersion { get; init; } = SchemaVersions.TaxDraft;

    public required string Id { get; init; }

    public required string Version { get; init; }

    public required int TaxYear { get; init; }

    /// <summary><c>unreviewed</c> or <c>reviewed</c>.</summary>
    public required string Status { get; init; }

    public string? ReviewedBy { get; init; }

    public required string Note { get; init; }

    public required IReadOnlyList<TaxPosition> Positions { get; init; }
}

/// <summary>A total of one position, in minor units of EUR.</summary>
public sealed record TaxLine(
    string Key,
    string Label,
    long Net,
    long Vat,
    long Gross,
    IReadOnlyList<string> Documents
);

/// <summary>A document left out of the totals, and why.</summary>
public sealed record TaxExclusion(string Document, string Reason);

/// <summary>What one counted document adds to a position, in minor units of EUR.</summary>
/// <param name="Document">The document counted for its transaction.</param>
/// <param name="Position">The position key.</param>
/// <param name="Date">The payment date, or the document date if no payment was found.</param>
/// <param name="Net"></param>
/// <param name="Vat"></param>
/// <param name="Gross"></param>
/// <param name="Rate">VAT rate label (<c>19%</c>, <c>7%</c>, <c>0%</c>, <c>mixed</c>, <c>unknown</c>).</param>
/// <param name="Conversion">For a foreign-currency document: how its amounts became EUR.</param>
public sealed record TaxContribution(
    string Document,
    string Position,
    DateOnly Date,
    long Net,
    long Vat,
    long Gross,
    string Rate,
    string? Conversion = null
);

/// <summary>Output VAT and input VAT by rate, in minor units of EUR.</summary>
public sealed record VatLine(string Side, string Rate, long Net, long Vat);

/// <summary>A tax draft (DESIGN.md §7.11). Always a draft: never for filing as it stands.</summary>
public sealed record TaxDraft
{
    public string SchemaVersion { get; init; } = SchemaVersions.TaxDraft;

    public required string MappingId { get; init; }

    public required string MappingVersion { get; init; }

    public required string MappingStatus { get; init; }

    public required int TaxYear { get; init; }

    public required IReadOnlyList<TaxLine> Lines { get; init; }

    public required IReadOnlyList<VatLine> Vat { get; init; }

    /// <summary>Every counted document and what it adds, so each total can be traced.</summary>
    public IReadOnlyList<TaxContribution> Contributions { get; init; } = [];

    public required IReadOnlyList<TaxExclusion> Excluded { get; init; }

    /// <summary>Documents counted whose date is the document date because no payment was found.</summary>
    public required IReadOnlyList<string> DatedByDocument { get; init; }

    public required IReadOnlyList<string> Warnings { get; init; }
}

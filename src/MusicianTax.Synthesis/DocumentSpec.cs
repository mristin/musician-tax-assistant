using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>How a document instance relates to a clean parent.</summary>
public enum VariantKind
{
    /// <summary>A clean, native document.</summary>
    None,

    /// <summary>All pages rasterized and degraded (a scan).</summary>
    Degraded,

    /// <summary>All pages rasterized without degradation.</summary>
    RasterClean,

    /// <summary>Some pages native, some rasterized (lightly degraded).</summary>
    Mixed,
}

/// <summary>Whether an invoice comes with CII XML.</summary>
public enum XmlMode
{
    None,

    /// <summary>Only the XML file (XRechnung-like).</summary>
    XmlOnly,

    /// <summary>A PDF with the XML embedded (ZUGFeRD-like).</summary>
    Hybrid,
}

/// <summary>
/// The canonical content of one document: everything a layout family needs to draw it, and
/// everything the annotation needs as document truth. Values are canonical; surface strings
/// are produced by realization at render time.
/// </summary>
public sealed record DocumentSpec
{
    public required string Id { get; init; }

    public required string WorldId { get; init; }

    public required string Split { get; init; }

    public required DocumentClass Class { get; init; }

    public required string Subtype { get; init; }

    public required string Family { get; init; }

    public required Party Issuer { get; init; }

    public required Party Recipient { get; init; }

    public required HouseStyle Style { get; init; }

    public required Currency Currency { get; init; }

    public required IReadOnlyList<string> TransactionIds { get; init; }

    /// <summary>The main transaction (null for statements and unknown documents).</summary>
    public EconomicTransaction? Transaction { get; init; }

    /// <summary>For cancellations: the cancelled transaction.</summary>
    public EconomicTransaction? Corrected { get; init; }

    public string? DocumentNumber { get; init; }

    public required DateOnly DocumentDate { get; init; }

    // Bank statements.
    public IReadOnlyList<PaymentEvent> StatementPayments { get; init; } = [];

    public Money? OpeningBalance { get; init; }

    public DateOnly? PeriodStart { get; init; }

    public DateOnly? PeriodEnd { get; init; }

    public string? AccountIban { get; init; }

    /// <summary>Parties by ID, to print counterparties of statement lines.</summary>
    public IReadOnlyDictionary<string, Party> Parties { get; init; } =
        new Dictionary<string, Party>();

    /// <summary>Fields that the issuer does not print on this document (document truth: absent).</summary>
    public IReadOnlySet<string> AbsentFields { get; init; } = new HashSet<string>();

    /// <summary>Deliberate hard cases: <c>ambiguous_date</c>, <c>vat_mismatch</c>, <c>two_totals</c>, <c>correction_overlay</c>, <c>carry_over</c>.</summary>
    public IReadOnlyList<string> HardCases { get; init; } = [];

    /// <summary>For the <c>vat_mismatch</c> hard case: the (wrong) VAT total printed.</summary>
    /// <summary>Whether the totals show a VAT breakdown table (rate, net, VAT, gross per rate).</summary>
    public bool VatTable { get; init; }

    public Money? PrintedVatTotal { get; init; }

    public string? SupplierId { get; init; }

    /// <summary>A short description of the musician (instrument, genre) for prose.</summary>
    public required string MusicianProfile { get; init; }

    /// <summary>A free-form subject such as the venue or event name for prose documents.</summary>
    public string? Subject { get; init; }

    public XmlMode Xml { get; init; }

    public int TaxYear { get; init; }
}

/// <summary>A planned variant of a clean document.</summary>
public sealed record VariantSpec(
    string Id,
    string ParentId,
    VariantKind Kind,
    SeverityTier Severity,
    string Split
);

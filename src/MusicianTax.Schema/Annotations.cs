namespace MusicianTax.Schema;

/// <summary>Whether a page carries a text layer.</summary>
public enum PageKind
{
    Native,
    Raster,
}

/// <summary>The geometry of a page.</summary>
public sealed record PageAnnotation
{
    /// <summary>1-based.</summary>
    public required int Index { get; init; }

    public required double WidthPt { get; init; }

    public required double HeightPt { get; init; }

    public int? WidthPx { get; init; }

    public int? HeightPx { get; init; }

    public int? Dpi { get; init; }

    public required PageKind Kind { get; init; }

    /// <summary>Maps the clean parent page to this page (normalized coordinates).</summary>
    public Homography? TransformFromParent { get; init; }
}

/// <summary>The semantic role of a text run.</summary>
public enum TokenRole
{
    Label,
    Value,
    Header,
    Static,
    Logo,
    Marker,
}

/// <summary>A maximal non-whitespace run inside one text operation.</summary>
public sealed record TokenAnnotation
{
    /// <summary><c>&lt;doc&gt;:p&lt;page&gt;:t&lt;index&gt;</c>.</summary>
    public required string Id { get; init; }

    public required int Page { get; init; }

    public required string Text { get; init; }

    public required BBox Box { get; init; }

    /// <summary>Set for rotated or warped variants.</summary>
    public Quad? Quad { get; init; }

    public required TokenRole Role { get; init; }

    public string? EntityId { get; init; }

    public string? FieldPath { get; init; }

    public bool IsSyntheticMarker { get; init; }

    public Visibility Visibility { get; init; } = Visibility.Visible;
}

/// <summary>A group of tokens that together show one value or label.</summary>
public sealed record EntityAnnotation
{
    public required string Id { get; init; }

    /// <summary>The field path for values (<c>gross_total</c>, <c>line_items[2].line_total</c>) or <c>label:&lt;field&gt;</c>.</summary>
    public required string FieldPath { get; init; }

    public required TokenRole Role { get; init; }

    public required int Page { get; init; }

    public required IReadOnlyList<string> TokenIds { get; init; }

    public required string VisibleText { get; init; }

    public required BBox Box { get; init; }

    public Visibility Visibility { get; init; } = Visibility.Visible;
}

/// <summary>A typed link between entities, e.g. a label and its value.</summary>
public sealed record RelationAnnotation(string Type, string From, string To);

/// <summary>The fields of one line item, as shown on the document.</summary>
public sealed record LineItemFields
{
    public required FieldValue<string> Description { get; init; }

    public required FieldValue<decimal> Quantity { get; init; }

    public required FieldValue<decimal> UnitPrice { get; init; }

    public required FieldValue<decimal> VatRate { get; init; }

    public required FieldValue<Money> LineTotal { get; init; }
}

/// <summary>The totals of one VAT rate, as shown.</summary>
public sealed record VatGroupFields
{
    public required FieldValue<decimal> Rate { get; init; }

    public required FieldValue<Money> Net { get; init; }

    public required FieldValue<Money> Vat { get; init; }

    public required FieldValue<Money> Gross { get; init; }
}

/// <summary>One booking line of a bank statement, as shown.</summary>
public sealed record StatementLineFields
{
    public required string PaymentId { get; init; }

    public required FieldValue<DateOnly> BookingDate { get; init; }

    public required FieldValue<string> Counterparty { get; init; }

    public required FieldValue<string> Reference { get; init; }

    public required FieldValue<Money> Amount { get; init; }
}

/// <summary>Document truth: what a document shows. Fields that make no sense are not applicable.</summary>
public sealed record DocumentFields
{
    public required FieldValue<string> DocumentNumber { get; init; }

    public required FieldValue<DateOnly> DocumentDate { get; init; }

    public required FieldValue<DateOnly> ServicePeriodStart { get; init; }

    public required FieldValue<DateOnly> ServicePeriodEnd { get; init; }

    public required FieldValue<DateOnly> DueDate { get; init; }

    public required FieldValue<string> IssuerName { get; init; }

    public required FieldValue<string> IssuerVatId { get; init; }

    public required FieldValue<string> IssuerTaxNumber { get; init; }

    public required FieldValue<string> IssuerIban { get; init; }

    public required FieldValue<string> RecipientName { get; init; }

    public required FieldValue<string> Currency { get; init; }

    public required FieldValue<Money> NetTotal { get; init; }

    public required FieldValue<Money> VatTotal { get; init; }

    public required FieldValue<Money> GrossTotal { get; init; }

    public required FieldValue<string> PrintedVatTreatment { get; init; }

    public required FieldValue<string> PaymentReference { get; init; }

    public required IReadOnlyList<LineItemFields> LineItems { get; init; }

    public required IReadOnlyList<VatGroupFields> VatBreakdown { get; init; }

    public required FieldValue<string> AccountIban { get; init; }

    public required FieldValue<Money> OpeningBalance { get; init; }

    public required FieldValue<Money> ClosingBalance { get; init; }

    public required IReadOnlyList<StatementLineFields> StatementLines { get; init; }
}

/// <summary>The annotation of one document instance (<c>annotations/&lt;doc_id&gt;.json</c>).</summary>
public sealed record DocumentAnnotation
{
    public string SchemaVersion { get; init; } = SchemaVersions.Annotation;

    public required string DocumentId { get; init; }

    public required DocumentClass Class { get; init; }

    public required string Subtype { get; init; }

    public required string Family { get; init; }

    public required string Language { get; init; }

    public required IReadOnlyList<string> TransactionIds { get; init; }

    public required IReadOnlyList<PageAnnotation> Pages { get; init; }

    public required IReadOnlyList<TokenAnnotation> Tokens { get; init; }

    public required IReadOnlyList<EntityAnnotation> Entities { get; init; }

    public required IReadOnlyList<RelationAnnotation> Relations { get; init; }

    public required DocumentFields Fields { get; init; }

    /// <summary>The rounding policy the totals follow (null if the document shows no computation).</summary>
    public RoundingPolicy? Rounding { get; init; }

    public required PricingMode? PricingMode { get; init; }

    /// <summary>Set when the document deliberately shows inconsistent amounts (never "fixed").</summary>
    public bool DeliberatelyInconsistent { get; init; }

    /// <summary>Names of the deliberate hard cases on this document.</summary>
    public IReadOnlyList<string> HardCases { get; init; } = [];
}

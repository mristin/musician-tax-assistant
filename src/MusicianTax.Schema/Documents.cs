namespace MusicianTax.Schema;

/// <summary>The document class (the classification target).</summary>
public enum DocumentClass
{
    Invoice,
    Receipt,
    BankStatement,
    Contract,
    RoyaltyStatement,
    Insurance,
    Administrative,
    Unknown,
}

/// <summary>The physical kind of a document file.</summary>
public enum DocumentKind
{
    /// <summary>A PDF with a text layer on every page.</summary>
    Native,

    /// <summary>A PDF whose pages are only images.</summary>
    Raster,

    /// <summary>A PDF with some native and some raster pages.</summary>
    Mixed,

    /// <summary>An e-invoice XML file (and, for hybrids, the PDF it is embedded in).</summary>
    Xml,
}

/// <summary>The severity tier of a scan simulation.</summary>
public enum SeverityTier
{
    None,
    Light,
    Medium,
    Severe,
}

/// <summary>One recorded degradation operation.</summary>
public sealed record DegradationOp(string Name, IReadOnlyDictionary<string, double> Parameters);

/// <summary>How a variant was derived from its clean parent.</summary>
public sealed record DegradationRecord(
    SeverityTier Severity,
    IReadOnlyList<DegradationOp> Operations,
    IReadOnlyList<Homography> PageTransforms
);

/// <summary>One row of <c>documents.jsonl</c>: a document instance.</summary>
public sealed record DocumentRecord
{
    public string SchemaVersion { get; init; } = SchemaVersions.Document;

    public required string Id { get; init; }

    public required DocumentClass Class { get; init; }

    /// <summary>A finer type such as <c>invoice_incoming</c>, <c>credit_note</c>, <c>till_receipt</c>.</summary>
    public required string Subtype { get; init; }

    public required string Family { get; init; }

    /// <summary>The issuing supplier from the shared pool, if any.</summary>
    public string? SupplierId { get; init; }

    /// <summary>The issuing party.</summary>
    public required string IssuerId { get; init; }

    public required string WorldId { get; init; }

    public required IReadOnlyList<string> TransactionIds { get; init; }

    public string? CleanParentId { get; init; }

    public DegradationRecord? Degradation { get; init; }

    public required DocumentKind Kind { get; init; }

    public required string Language { get; init; }

    public required int PageCount { get; init; }

    /// <summary>Path relative to the dataset root.</summary>
    public required string File { get; init; }

    /// <summary>SHA-256 of the file; for XML documents of the XML file.</summary>
    public required string Sha256 { get; init; }

    /// <summary>The XML file for e-invoices and hybrids.</summary>
    public string? XmlFile { get; init; }

    /// <summary>For e-invoice fixtures: <c>unverified</c> until official XSD/Schematron validation passes.</summary>
    public string? Conformance { get; init; }

    public required string Split { get; init; }
}

namespace MusicianTax.Schema;

/// <summary>What kind of file was ingested.</summary>
public enum SourceKind
{
    Pdf,
    Xml,
}

/// <summary>Where the text of a page or a word comes from (DESIGN.md §7.3.1).</summary>
public enum TextSource
{
    /// <summary>The text layer of the PDF.</summary>
    PdfText,

    /// <summary>Optical character recognition of the rendered page.</summary>
    Ocr,

    /// <summary>No text: an empty page, or OCR was not run.</summary>
    None,
}

/// <summary>Where structured e-invoice data comes from.</summary>
public enum EInvoiceSource
{
    /// <summary>The ingested file is the XML.</summary>
    Xml,

    /// <summary>The XML is embedded in the ingested PDF (hybrid, ZUGFeRD/Factur-X).</summary>
    EmbeddedXml,
}

/// <summary>The font of a word from a text layer.</summary>
public sealed record FontInfo(string Name, double SizePt, bool Bold);

/// <summary>How a page was rasterized for OCR.</summary>
public sealed record RasterInfo(int Dpi, int WidthPx, int HeightPx);

/// <summary>One page of an ingested document.</summary>
public sealed record IngestedPage
{
    /// <summary>1-based.</summary>
    public required int Index { get; init; }

    /// <summary>Width of the displayed page (after rotation) in points.</summary>
    public required double WidthPt { get; init; }

    public required double HeightPt { get; init; }

    /// <summary>The page's <c>/Rotate</c> in degrees (0, 90, 180, 270).</summary>
    public required int Rotation { get; init; }

    public required TextSource Source { get; init; }

    public required bool HasImages { get; init; }

    public RasterInfo? Raster { get; init; }
}

/// <summary>A word: a run of characters without whitespace, with its place on the page.</summary>
public sealed record IngestedWord
{
    /// <summary><c>p&lt;page&gt;:w&lt;index&gt;</c>, in reading order.</summary>
    public required string Id { get; init; }

    public required int Page { get; init; }

    public required string Text { get; init; }

    /// <summary>Normalized page coordinates, origin top-left (as in annotations, DESIGN.md §5.4).</summary>
    public required BBox Box { get; init; }

    /// <summary>Set when the word is rotated or skewed.</summary>
    public Quad? Quad { get; init; }

    public required TextSource Source { get; init; }

    /// <summary>1 for text layers; for OCR the raw (uncalibrated) mean character probability.</summary>
    public required double Confidence { get; init; }

    public FontInfo? Font { get; init; }

    /// <summary>The line (ID) the word belongs to.</summary>
    public required string Line { get; init; }
}

/// <summary>A line of words, in reading order.</summary>
public sealed record IngestedLine
{
    /// <summary><c>p&lt;page&gt;:l&lt;index&gt;</c>.</summary>
    public required string Id { get; init; }

    public required int Page { get; init; }

    public required IReadOnlyList<string> Words { get; init; }

    public required BBox Box { get; init; }

    /// <summary>Direction of the baseline in degrees, counter-clockwise (0: left to right).</summary>
    public required double Angle { get; init; }

    public required string Block { get; init; }
}

/// <summary>A block of lines that are read together (a paragraph, an address, a table cell column).</summary>
public sealed record IngestedBlock
{
    /// <summary><c>p&lt;page&gt;:b&lt;index&gt;</c>.</summary>
    public required string Id { get; init; }

    public required int Page { get; init; }

    public required IReadOnlyList<string> Lines { get; init; }

    public required BBox Box { get; init; }
}

/// <summary>Structured data of an e-invoice (DESIGN.md §7.3.4).</summary>
public sealed record EInvoice
{
    public required EInvoiceSource Source { get; init; }

    /// <summary><c>cii</c> (UN/CEFACT Cross Industry Invoice) or <c>ubl</c> (OASIS UBL 2.1).</summary>
    public required string Syntax { get; init; }

    /// <summary>The file name of the attachment, for embedded XML.</summary>
    public string? AttachmentName { get; init; }

    /// <summary>The guideline (profile) ID of the document context, if given.</summary>
    public string? Profile { get; init; }

    /// <summary>The UN/CEFACT document type code (380 invoice, 381 credit note, 384 corrected).</summary>
    public string? TypeCode { get; init; }

    /// <summary><c>unverified</c> until XSD and Schematron validation exist.</summary>
    public required string Conformance { get; init; }

    /// <summary>
    /// The values of the XML. Present values carry the XML text as visible text and no
    /// evidence; fields the XML does not have are absent, bank statement fields not applicable.
    /// </summary>
    public required DocumentFields Fields { get; init; }
}

/// <summary>A disagreement between sources, e.g. an XML value the PDF does not show.</summary>
/// <param name="Kind">For example <c>einvoice_value_not_in_text</c>.</param>
/// <param name="Field">The field path.</param>
/// <param name="Detail">A short explanation; it quotes at most the value in question.</param>
public sealed record Discrepancy(string Kind, string Field, string Detail);

/// <summary>The result of ingesting one file (DESIGN.md §7.3.2).</summary>
public sealed record IngestedDocument
{
    public string SchemaVersion { get; init; } = SchemaVersions.Ingestion;

    /// <summary>Changes whenever a change of the pipeline can change its output.</summary>
    public required string PipelineVersion { get; init; }

    public required string SourceSha256 { get; init; }

    public required SourceKind SourceKind { get; init; }

    public required long FileSize { get; init; }

    public required IReadOnlyList<IngestedPage> Pages { get; init; }

    /// <summary>All words, in reading order (page by page).</summary>
    public required IReadOnlyList<IngestedWord> Words { get; init; }

    public required IReadOnlyList<IngestedLine> Lines { get; init; }

    public required IReadOnlyList<IngestedBlock> Blocks { get; init; }

    public EInvoice? EInvoice { get; init; }

    public required IReadOnlyList<Discrepancy> Discrepancies { get; init; }

    /// <summary>Recoverable problems; they never quote document content.</summary>
    public required IReadOnlyList<string> Problems { get; init; }
}

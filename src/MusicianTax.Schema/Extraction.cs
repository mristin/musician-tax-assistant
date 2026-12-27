namespace MusicianTax.Schema;

/// <summary>Where the fields of an extraction come from (DESIGN.md §7.5.7).</summary>
public enum ExtractionSource
{
    /// <summary>The structured data of an XML e-invoice.</summary>
    EInvoice,

    /// <summary>The learned word tagger and the decoder.</summary>
    Model,

    /// <summary>The keyword and value-type rules (M0).</summary>
    Rules,
}

/// <summary>The fields read from one document, with their states and evidence.</summary>
public sealed record DocumentExtraction
{
    public string SchemaVersion { get; init; } = SchemaVersions.Extraction;

    public required string ModelVersion { get; init; }

    public required string SourceSha256 { get; init; }

    /// <summary>The class the extraction assumed (from the classification).</summary>
    public required string Class { get; init; }

    public required ExtractionSource Source { get; init; }

    public required DocumentFields Fields { get; init; }

    /// <summary>Raw (uncalibrated) scores of the present values, by field path.</summary>
    public required IReadOnlyDictionary<string, double> Scores { get; init; }

    /// <summary>Reasons to review, by field path (ambiguous, illegible, low score, …).</summary>
    public required IReadOnlyList<string> Review { get; init; }

    /// <summary>
    /// Every value read for a header field, best first (the chosen one included), so that
    /// later checks (Phase 5) can choose another reading without reading the page again.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ValueCandidate>> Alternatives { get; init; } =
        new Dictionary<string, IReadOnlyList<ValueCandidate>>();
}

/// <summary>One reading of a field: the parsed value (as JSON), the text, a raw score and the evidence.</summary>
public sealed record ValueCandidate(
    System.Text.Json.Nodes.JsonNode Value,
    string VisibleText,
    double Score,
    IReadOnlyList<EvidenceRef> Evidence
);

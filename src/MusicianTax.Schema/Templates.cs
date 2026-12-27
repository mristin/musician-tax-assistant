namespace MusicianTax.Schema;

/// <summary>How a template finds a field's value (DESIGN.md §7.7.2).</summary>
public enum AnchorKind
{
    /// <summary>The value follows a label in the same row.</summary>
    Left,

    /// <summary>The value lies in a row below a label, at a fixed horizontal offset.</summary>
    Above,

    /// <summary>No label: the value lies at a fixed position of the page.</summary>
    Position,
}

/// <summary>Where one header field of a template is printed.</summary>
/// <param name="Field">Header field, as in <see cref="DocumentFields"/> (snake case).</param>
/// <param name="Kind">How the value is found.</param>
/// <param name="Anchor">The label's words, folded and with digits masked; empty for <see cref="AnchorKind.Position"/>.</param>
/// <param name="Page">1-based page of the value.</param>
/// <param name="AnchorBox">The label's box (normalized page coordinates).</param>
/// <param name="ValueBox">The value's box in the reviewed document.</param>
/// <param name="ValueWords">Number of words of the value in the reviewed document.</param>
public sealed record FieldRule(
    string Field,
    AnchorKind Kind,
    string Anchor,
    int Page,
    BBox AnchorBox,
    BBox ValueBox,
    int ValueWords
);

/// <summary>
/// A layout learned from reviewed documents of one house style (DESIGN.md §7.7). Holds no
/// values of the documents it was learned from, only label words and positions.
/// </summary>
public sealed record DocumentTemplate
{
    public string SchemaVersion { get; init; } = SchemaVersions.Templates;

    /// <summary>Stable id: derived from the first reviewed document.</summary>
    public required string Id { get; init; }

    /// <summary>Starts at 1; every review that changes a rule adds one.</summary>
    public required int Version { get; init; }

    /// <summary>The fingerprint of the first reviewed document (hexadecimal).</summary>
    public required string Fingerprint { get; init; }

    public required IReadOnlyList<FieldRule> Rules { get; init; }

    /// <summary>SHA-256 of the reviewed documents, oldest first.</summary>
    public required IReadOnlyList<string> LearnedFrom { get; init; }

    /// <summary>
    /// Header fields the model got wrong on a reviewed document of this template (the user
    /// corrected them). Under the adaptive policy the template's reading replaces the model's
    /// for exactly these fields.
    /// </summary>
    public IReadOnlyList<string> OverrideFields { get; init; } = [];
}

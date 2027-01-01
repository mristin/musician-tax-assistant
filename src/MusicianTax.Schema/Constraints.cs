using System.Text.Json.Nodes;

namespace MusicianTax.Schema;

/// <summary>The outcome of one check (DESIGN.md §7.6.1).</summary>
public enum CheckStatus
{
    Satisfied,
    Violated,

    /// <summary>A value the check needs is not present.</summary>
    NotCheckable,
}

/// <summary>One check of the amounts or dates of a document.</summary>
/// <param name="Name">For example <c>net_vat_gross</c>.</param>
/// <param name="Status">Satisfied, violated or not checkable.</param>
/// <param name="Fields">The field paths the check reads.</param>
/// <param name="Detail">The computation, in minor units (no document text).</param>
public sealed record CheckResult(
    string Name,
    CheckStatus Status,
    IReadOnlyList<string> Fields,
    string Detail
);

/// <summary>A reading that replaced the extracted value, and the checks that decided it.</summary>
public sealed record ConstraintDecision(
    string Field,
    JsonNode? From,
    JsonNode To,
    IReadOnlyList<string> Checks
);

/// <summary>A value that follows from printed values but is not printed itself (never written into the fields).</summary>
public sealed record Derivation(string Field, JsonNode Value, string Formula);

/// <summary>The checks of one document (DESIGN.md §7.6.3).</summary>
public sealed record ConstraintReport
{
    public string SchemaVersion { get; init; } = SchemaVersions.Constraints;

    public required string SourceSha256 { get; init; }

    public required IReadOnlyList<CheckResult> Checks { get; init; }

    public required IReadOnlyList<ConstraintDecision> Decisions { get; init; }

    public required IReadOnlyList<Derivation> Derivable { get; init; }

    /// <summary>The fields after the decisions.</summary>
    public required DocumentFields Fields { get; init; }

    public required IReadOnlyList<string> Review { get; init; }
}

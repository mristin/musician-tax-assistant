namespace MusicianTax.Schema;

/// <summary>The split names.</summary>
/// <summary>Document subtypes with a meaning outside the classifier.</summary>
public static class Subtypes
{
    public const string Cancellation = "cancellation";

    /// <summary>A supplier's credit note to the user: it reduces an expense.</summary>
    public const string CreditNoteIncoming = "credit_note_incoming";

    /// <summary>
    /// Whether a document of this subtype reverses an earlier one: it is subtracted however
    /// its amounts are printed.
    /// </summary>
    public static bool Reverses(string? subtype) => subtype is Cancellation or CreditNoteIncoming;
}

public static class Splits
{
    public const string Train = "train";
    public const string Validation = "validation";

    /// <summary>Validation on a layout family that no other non-test split trains on.</summary>
    public const string ValidationUnseenTemplate = "validation_unseen_template";
    public const string Calibration = "calibration";
    public const string TestIid = "test_iid";
    public const string TestUnseenSupplier = "test_unseen_supplier";
    public const string TestUnseenTemplate = "test_unseen_template";
    public const string TestUnseenJoint = "test_unseen_joint";
    public const string TestUnknown = "test_unknown";

    public static readonly IReadOnlyList<string> All =
    [
        Train,
        Validation,
        ValidationUnseenTemplate,
        Calibration,
        TestIid,
        TestUnseenSupplier,
        TestUnseenTemplate,
        TestUnseenJoint,
        TestUnknown,
    ];

    /// <summary>Whether worlds of this split may use held-out suppliers.</summary>
    public static bool UsesHeldOutSuppliers(string split) =>
        split is TestUnseenSupplier or TestUnseenJoint;

    /// <summary>Whether worlds of this split may use held-out layout families.</summary>
    public static bool UsesHeldOutFamilies(string split) =>
        split is TestUnseenTemplate or TestUnseenJoint;

    /// <summary>
    /// Whether worlds of this split may use the validation family (held out from training):
    /// all of <see cref="ValidationUnseenTemplate"/> and half of the calibration worlds.
    /// </summary>
    public static bool UsesValidationFamilies(string split) =>
        split is ValidationUnseenTemplate or Calibration;
}

/// <summary>One row of <c>splits.jsonl</c>.</summary>
/// <param name="Kind"><c>world</c> or <c>document</c>.</param>
/// <param name="Id">The world or document ID.</param>
/// <param name="Split">The split name.</param>
public sealed record SplitRecord(string Kind, string Id, string Split)
{
    public string SchemaVersion { get; init; } = SchemaVersions.Split;
}

/// <summary><c>dataset.json</c>: what produced a dataset. It contains nothing time- or machine-dependent.</summary>
public sealed record DatasetManifest
{
    public string SchemaVersion { get; init; } = SchemaVersions.Dataset;

    public required string Name { get; init; }

    public required string GeneratorVersion { get; init; }

    public required ulong Seed { get; init; }

    public required string ConfigSha256 { get; init; }

    public required System.Text.Json.Nodes.JsonNode Config { get; init; }

    public required int WorldCount { get; init; }

    public required int DocumentCount { get; init; }

    public required IReadOnlyDictionary<string, int> DocumentsPerSplit { get; init; }

    public required IReadOnlyDictionary<string, int> DocumentsPerClass { get; init; }

    public required IReadOnlyList<string> HeldOutSuppliers { get; init; }

    public required IReadOnlyList<string> HeldOutFamilies { get; init; }

    /// <summary>Families held out from training for validation and calibration (not for test).</summary>
    public IReadOnlyList<string> ValidationFamilies { get; init; } = [];
}

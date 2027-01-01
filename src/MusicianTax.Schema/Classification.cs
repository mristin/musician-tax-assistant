namespace MusicianTax.Schema;

/// <summary>
/// Who the user is: the classifier needs it to tell income from expense (an invoice the
/// user issued is income). Stays on the user's machine.
/// </summary>
public sealed record UserProfile
{
    public string SchemaVersion { get; init; } = SchemaVersions.Profile;

    /// <summary>Names as printed (person and trading names), e.g. <c>Felix Haas</c>.</summary>
    public IReadOnlyList<string> Names { get; init; } = [];

    public IReadOnlyList<string> Ibans { get; init; } = [];

    public IReadOnlyList<string> VatIds { get; init; } = [];

    public IReadOnlyList<string> TaxNumbers { get; init; } = [];

    /// <summary>The profile of a party of the synthetic dataset.</summary>
    public static UserProfile From(Party party) =>
        new()
        {
            Names =
            [
                party.Name,
                .. party.Account is { } a && a.HolderName != party.Name
                    ? [a.HolderName]
                    : Array.Empty<string>(),
            ],
            Ibans = party.Account is { } acc ? [acc.Iban] : [],
            VatIds = party.VatId is { } v ? [v] : [],
            TaxNumbers = party.TaxNumber is { } t ? [t] : [],
        };
}

/// <summary>How the direction of a document was decided.</summary>
public enum DirectionBasis
{
    /// <summary>Fixed by the subtype (e.g. a till receipt is an expense).</summary>
    Subtype,

    /// <summary>The subtype depends on who issued it, which the profile settles.</summary>
    Profile,

    /// <summary>Not decided (no profile for an invoice, or out of scope).</summary>
    None,
}

/// <summary>A decision of one head with the raw (uncalibrated) score of every value.</summary>
public sealed record HeadResult
{
    public required string Value { get; init; }

    /// <summary>Raw scores (SVM margins or model probabilities), by value, best first.</summary>
    public required IReadOnlyList<ScoredValue> Scores { get; init; }

    /// <summary>
    /// Score of the best value minus the second best among the values allowed (a subtype
    /// must belong to the class); 1e6 when only one value is allowed.
    /// </summary>
    public required double Margin { get; init; }
}

/// <summary>A value with its raw score.</summary>
public sealed record ScoredValue(string Value, double Score);

/// <summary>The direction of a document from the user's point of view.</summary>
public sealed record DirectionResult(string Value, DirectionBasis Basis);

/// <summary>The printed VAT statement and the words that show it.</summary>
public sealed record VatTreatmentResult(string Value, IReadOnlyList<string> Evidence);

/// <summary>
/// The out-of-scope decision (DESIGN.md §7.4.5): out of scope if the similarity to the
/// training documents is below <paramref name="Threshold"/> or fewer than
/// <paramref name="MinAmounts"/> amounts are printed (D41).
/// </summary>
/// <param name="Similarity">Mean cosine similarity to the nearest training documents.</param>
/// <param name="Threshold">The similarity threshold.</param>
/// <param name="IsOutOfScope">The decision.</param>
/// <param name="Amounts">The number of words that read as an amount of money.</param>
/// <param name="MinAmounts">The fewest amounts an in-scope document prints (0: no rule).</param>
public sealed record OutOfScopeResult(
    double Similarity,
    double Threshold,
    bool IsOutOfScope,
    int Amounts = 0,
    int MinAmounts = 0
);

/// <summary>A feature that pushed a head towards its value.</summary>
public sealed record Contribution(string Feature, double Weight);

/// <summary>Why a head decided as it did: the strongest contributions.</summary>
public sealed record Explanation(string Head, string Value, IReadOnlyList<Contribution> Top);

/// <summary>The classification of one document (DESIGN.md §7.4.7).</summary>
public sealed record DocumentClassification
{
    public string SchemaVersion { get; init; } = SchemaVersions.Classification;

    public required string ModelVersion { get; init; }

    public required string SourceSha256 { get; init; }

    /// <summary>The class (<c>unknown</c> if out of scope); <see cref="ClassHead"/> keeps the in-scope scores.</summary>
    public required string Class { get; init; }

    public required HeadResult ClassHead { get; init; }

    public required HeadResult Subtype { get; init; }

    public required DirectionResult Direction { get; init; }

    /// <summary>Null for bank statements; for out-of-scope documents a best guess (see <see cref="Review"/>).</summary>
    public HeadResult? Purpose { get; init; }

    public required VatTreatmentResult PrintedVatTreatment { get; init; }

    public required OutOfScopeResult OutOfScope { get; init; }

    /// <summary>Set when an e-invoice decided class and subtype.</summary>
    public bool FromEInvoice { get; init; }

    public required IReadOnlyList<Explanation> Explanations { get; init; }

    /// <summary>Reasons why a human should review this result.</summary>
    public required IReadOnlyList<string> Review { get; init; }
}

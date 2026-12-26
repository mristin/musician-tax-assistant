using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>
/// One fictitious musician over one tax year: the unit of generation and of splitting. A
/// world is closed under all links (statements, combined transfers, cancellations).
/// </summary>
public sealed record World
{
    public required string Id { get; init; }

    public required int Index { get; init; }

    public required string Split { get; init; }

    /// <summary>Worlds that contain only unknown (out-of-scope) documents.</summary>
    public bool UnknownOnly { get; init; }

    public required Party Musician { get; init; }

    /// <summary>World-local parties plus the shared suppliers this world uses.</summary>
    public required IReadOnlyList<Party> Parties { get; init; }

    public required IReadOnlyList<EconomicTransaction> Transactions { get; init; }

    public required IReadOnlyList<PaymentEvent> Payments { get; init; }

    public required IReadOnlyList<DocumentSpec> Documents { get; init; }

    public required IReadOnlyList<VariantSpec> Variants { get; init; }

    /// <summary>The number of document instances (clean documents plus variants).</summary>
    public int DocumentCount => Documents.Count + Variants.Count;
}

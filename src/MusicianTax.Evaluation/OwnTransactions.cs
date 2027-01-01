using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>
/// The transactions a document is evidence of. A correcting document (a cancellation, a
/// supplier's credit note) lists the transaction it corrects next to its own, but it is not
/// a second copy of the original: both are booked, and each is paid by its own payment.
/// </summary>
public static class OwnTransactions
{
    /// <summary>The listed transactions that no other listed transaction corrects.</summary>
    public static IReadOnlyList<string> Of(
        IReadOnlyList<string> transactionIds,
        IReadOnlyDictionary<string, EconomicTransaction> transactions
    )
    {
        var corrected = transactionIds
            .Select(id => transactions.GetValueOrDefault(id)?.CorrectsTransactionId)
            .OfType<string>()
            .ToHashSet(StringComparer.Ordinal);
        return [.. transactionIds.Where(id => !corrected.Contains(id))];
    }
}

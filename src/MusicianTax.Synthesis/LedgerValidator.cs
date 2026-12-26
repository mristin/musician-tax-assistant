using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>Validates the economic ground truth of a world: arithmetic, links and payments.</summary>
public static class LedgerValidator
{
    /// <summary>All problems found; empty if the world is consistent.</summary>
    public static IReadOnlyList<string> Validate(World world) =>
        Validate(
            world.Transactions,
            world.Payments,
            world.Documents.Select(d => (d.Id, d.TransactionIds)),
            world.Parties
        );

    /// <summary>Validate transactions, payments and the document links.</summary>
    public static IReadOnlyList<string> Validate(
        IReadOnlyList<EconomicTransaction> transactions,
        IReadOnlyList<PaymentEvent> payments,
        IEnumerable<(string Id, IReadOnlyList<string> TransactionIds)> documents,
        IReadOnlyList<Party> parties
    )
    {
        var problems = new List<string>();
        var txById = new Dictionary<string, EconomicTransaction>(StringComparer.Ordinal);
        foreach (var t in transactions)
        {
            if (!txById.TryAdd(t.Id, t))
            {
                problems.Add($"{t.Id}: duplicate transaction ID");
            }

            problems.AddRange(TransactionMath.Verify(t));
        }

        var partyIds = parties.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var t in transactions)
        {
            if (!partyIds.Contains(t.CounterpartyId))
            {
                problems.Add($"{t.Id}: unknown counterparty {t.CounterpartyId}");
            }

            if (t.CorrectsTransactionId is { } c && !txById.ContainsKey(c))
            {
                problems.Add($"{t.Id}: corrects unknown transaction {c}");
            }

            if (t.ServiceStart > t.ServiceEnd)
            {
                problems.Add($"{t.Id}: service period ends before it starts");
            }
        }

        var allocated = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var p in payments)
        {
            long sum = 0;
            foreach (var a in p.Allocations)
            {
                if (!txById.TryGetValue(a.TransactionId, out var t))
                {
                    problems.Add($"{p.Id}: allocation to unknown transaction {a.TransactionId}");
                    continue;
                }

                if (a.Amount.Currency != t.Currency || p.Amount.Currency != t.Currency)
                {
                    problems.Add($"{p.Id}: currency differs from transaction {t.Id}");
                    continue;
                }

                sum += a.Amount.Minor * (t.Direction == Direction.Income ? 1 : -1);
                allocated[t.Id] = allocated.GetValueOrDefault(t.Id) + a.Amount.Minor;
            }

            if (sum != p.Amount.Minor)
            {
                problems.Add(
                    $"{p.Id}: allocations ({sum}) do not add up to the amount ({p.Amount.Minor})"
                );
            }

            if (p.Kind is PaymentKind.Unpaid or PaymentKind.WrittenOff or PaymentKind.Cancellation)
            {
                if (p.Date is not null || !p.Amount.IsZero)
                {
                    problems.Add($"{p.Id}: a {p.Kind} event must have no date and a zero amount");
                }
            }
            else if (p.Date is null)
            {
                problems.Add($"{p.Id}: a {p.Kind} payment needs a date");
            }

            if (!partyIds.Contains(p.CounterpartyId))
            {
                problems.Add($"{p.Id}: unknown counterparty {p.CounterpartyId}");
            }
        }

        foreach (var (id, total) in allocated)
        {
            var gross = txById[id].GrossTotal.Minor;
            var within = gross >= 0 ? total >= 0 && total <= gross : total <= 0 && total >= gross;
            if (!within)
            {
                problems.Add($"{id}: payments ({total}) exceed the gross total ({gross})");
            }
        }

        foreach (var (docId, txIds) in documents)
        {
            foreach (var t in txIds)
            {
                if (!txById.ContainsKey(t))
                {
                    problems.Add($"{docId}: links unknown transaction {t}");
                }
            }
        }

        foreach (var t in transactions)
        {
            if (
                t.ExpectedDocuments.Count > 0
                && t.GeneratedDocuments.Count == 0
                && t.CorrectsTransactionId is null
                && !t.ReviewRequired.Contains("missing_document")
                && t.Note != "cancelled by a Storno"
            )
            {
                problems.Add($"{t.Id}: expected documents are missing without being declared");
            }
        }

        return problems;
    }
}

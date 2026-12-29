using System.Globalization;
using MusicianTax.Schema;

namespace MusicianTax.Reconciliation;

/// <summary>What reconciliation says about one evidence document, as the tax draft needs it.</summary>
/// <param name="Group">The evidence group (<c>g&lt;n&gt;</c>): copies of one transaction share it.</param>
/// <param name="PaymentDate">The first transfer that pays the group, or null if none was found.</param>
/// <param name="PaidEur">
/// What was booked in EUR for the group, when every matched transfer pays this group only;
/// used for foreign-currency documents.
/// </param>
/// <param name="Matched">
/// Whether a transfer was matched to the group, even one whose booking date was not read.
/// </param>
public sealed record EvidencePayment(
    string Group,
    DateOnly? PaymentDate,
    Money? PaidEur,
    bool Matched = false
);

/// <summary>Turns a <see cref="Reconciliation"/> into per-document payment facts (DESIGN.md §7.11.2).</summary>
public static class PaymentFacts
{
    /// <summary>The facts of every evidence document of <paramref name="rec"/>, by its ID.</summary>
    public static IReadOnlyDictionary<string, EvidencePayment> Of(
        Reconciliation rec,
        IReadOnlyList<StatementEntry> lines
    )
    {
        ArgumentNullException.ThrowIfNull(rec);
        ArgumentNullException.ThrowIfNull(lines);
        var lineById = lines.ToDictionary(l => l.Id, StringComparer.Ordinal);
        var facts = new Dictionary<string, EvidencePayment>(StringComparer.Ordinal);
        for (var g = 0; g < rec.EvidenceGroups.Count; g++)
        {
            // A partial payment counts from its first transfer.
            var dates = rec.LineGroupsOf(g)
                .SelectMany(l => rec.LineGroups[l])
                .Select(id => lineById[id].Date)
                .Where(x => x is not null)
                .ToList();
            DateOnly? date = dates.Count > 0 ? dates.Min() : null;
            // What was booked in EUR, for foreign-currency evidence (one transaction only).
            var amounts = rec.LineGroupsOf(g)
                .Select(l =>
                    rec.LineGroups[l]
                        .Select(id => lineById[id].Amount)
                        .FirstOrDefault(a => a is not null)
                )
                .Where(a => a is { } m && m.Currency == Currency.Eur)
                .Select(a => Math.Abs(a!.Value.Minor))
                .ToList();
            var single = rec
                .Matches.Where(m => m.EvidenceGroup == g)
                .All(m => rec.Matches.Count(x => x.LineGroup == m.LineGroup) == 1);
            Money? paidEur =
                amounts.Count > 0 && single ? new Money(amounts.Sum(), Currency.Eur) : null;
            var group = "g" + g.ToString(CultureInfo.InvariantCulture);
            foreach (var id in rec.EvidenceGroups[g])
            {
                facts[id] = new EvidencePayment(group, date, paidEur, rec.LineGroupsOf(g).Any());
            }
        }

        return facts;
    }
}

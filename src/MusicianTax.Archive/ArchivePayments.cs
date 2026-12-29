using System.Globalization;
using System.Text.Json;
using MusicianTax.Reconciliation;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.Archive;

/// <summary>A transfer, or several, that pay one transaction evidenced by one or more documents.</summary>
/// <param name="Documents">The archive IDs of the evidence documents (copies of one transaction).</param>
/// <param name="Lines">The statement lines; their IDs are <c>&lt;statement id&gt;#&lt;line index&gt;</c>.</param>
/// <param name="Score">The Fellegi–Sunter score of the link (sum matches: the smallest part).</param>
/// <param name="Kind">One-to-one, partial payments or one combined transfer.</param>
public sealed record PaymentLink(
    IReadOnlyList<long> Documents,
    IReadOnlyList<StatementEntry> Lines,
    double Score,
    MatchKind Kind
);

/// <summary>Reconciliation of a whole archive (DESIGN.md §7.8): documents ↔ bank statement lines.</summary>
/// <param name="Links">Matched transactions, by the date of their first document.</param>
/// <param name="Unpaid">Evidence groups (archive IDs) for which no payment was found.</param>
/// <param name="UnmatchedLines">Statement lines that pay no document of the archive.</param>
/// <param name="Facts">Group, payment date and EUR amount per evidence document (archive ID as text).</param>
/// <param name="Coverage">The days covered by the archive's bank statements.</param>
public sealed record ArchiveReconciliation(
    IReadOnlyList<PaymentLink> Links,
    IReadOnlyList<IReadOnlyList<long>> Unpaid,
    IReadOnlyList<StatementEntry> UnmatchedLines,
    IReadOnlyDictionary<string, EvidencePayment> Facts,
    IReadOnlyList<(DateOnly Start, DateOnly End)> Coverage
);

/// <summary>Reconciliation and tax-draft input for the documents of an archive; used by the CLI and the desktop application.</summary>
public static class ArchivePayments
{
    private static string Key(DocumentRow d) => d.Id.ToString(CultureInfo.InvariantCulture);

    /// <summary>Runs the reconciler over every evidence document and every bank statement line of the archive.</summary>
    public static ArchiveReconciliation Reconcile(
        IReadOnlyList<DocumentRow> documents,
        ReconcilerModel model
    )
    {
        ArgumentNullException.ThrowIfNull(documents);
        ArgumentNullException.ThrowIfNull(model);
        var ordered = documents.OrderBy(d => d.Id).ToList();
        var evidence = ordered
            .Where(d => TaxDraftBuilder.EvidenceClasses.Contains(d.Class))
            .Select(d => Evidence.Of(Key(d), d.Fields))
            .ToList();
        var statements = ordered.Where(d => d.Class == "bank_statement").ToList();
        var lines = statements.SelectMany(d => StatementEntry.Of(Key(d), d.Fields)).ToList();
        var rec = Reconciler.Run(model, evidence, lines);
        var lineById = lines.ToDictionary(l => l.Id, StringComparer.Ordinal);
        var evidenceById = evidence.ToDictionary(e => e.Id, StringComparer.Ordinal);

        static long Id(string key) => long.Parse(key, CultureInfo.InvariantCulture);
        var links = rec
            .Matches.Select(m => new PaymentLink(
                [.. rec.EvidenceGroups[m.EvidenceGroup].Select(Id).Order()],
                [.. rec.LineGroups[m.LineGroup].Select(id => lineById[id])],
                m.Score,
                m.Kind
            ))
            .OrderBy(l =>
                l.Documents.Select(d => evidenceById[d.ToString(CultureInfo.InvariantCulture)].Date)
                    .Min()
                ?? DateOnly.MaxValue
            )
            .ThenBy(l => l.Documents[0])
            .ToList();
        var paidGroups = rec.Matches.Select(m => m.EvidenceGroup).ToHashSet();
        var unpaid = Enumerable
            .Range(0, rec.EvidenceGroups.Count)
            .Where(g => !paidGroups.Contains(g))
            .Select(g => (IReadOnlyList<long>)[.. rec.EvidenceGroups[g].Select(Id).Order()])
            .OrderBy(g => g[0])
            .ToList();
        var usedLines = rec.Matches.SelectMany(m => rec.LineGroups[m.LineGroup]).ToHashSet();
        var unmatched = lines.Where(l => !usedLines.Contains(l.Id)).ToList();
        return new ArchiveReconciliation(
            links,
            unpaid,
            unmatched,
            PaymentFacts.Of(rec, lines),
            StatementCoverage.Of(statements.Select(d => d.Fields))
        );
    }

    /// <summary>
    /// The draft items of the archive's evidence documents. Without a reconciliation, every
    /// document is its own group and dated by its document date; with one, copies of a
    /// transaction are counted once, payment dates are used and invoices whose payment is
    /// missing from covered statements are left out (DESIGN.md §7.11.2).
    /// </summary>
    public static IReadOnlyList<DraftItem> DraftItems(
        IReadOnlyList<DocumentRow> documents,
        ArchiveReconciliation? reconciliation,
        int taxYear
    )
    {
        ArgumentNullException.ThrowIfNull(documents);
        return
        [
            .. documents
                .Where(d => TaxDraftBuilder.EvidenceClasses.Contains(d.Class))
                .OrderBy(d => d.Id)
                .Select(d =>
                {
                    var c = JsonSerializer.Deserialize<DocumentClassification>(
                        d.ClassificationJson,
                        Json.Compact
                    )!;
                    var f = d.Fields;
                    var fact = reconciliation?.Facts.GetValueOrDefault(Key(d));
                    var paid = fact?.PaymentDate;
                    return new DraftItem(
                        Key(d),
                        d.Direction,
                        c.Purpose?.Value,
                        f.DocumentDate is FieldValue<DateOnly>.Present dt ? dt.Value : null,
                        paid,
                        f.NetTotal is FieldValue<Money>.Present n ? n.Value : null,
                        f.VatTotal is FieldValue<Money>.Present v ? v.Value : null,
                        f.GrossTotal is FieldValue<Money>.Present g ? g.Value : null,
                        d.Reviewed,
                        fact?.Group ?? d.Sha256,
                        reconciliation is null
                            ? PaymentStatus.Unknown
                            : StatementCoverage.Status(
                                d.Class,
                                f,
                                paid,
                                reconciliation.Coverage,
                                taxYear,
                                fact?.Matched ?? false
                            ),
                        Reverses: Subtypes.Reverses(c.Subtype.Value),
                        PaidEur: fact?.PaidEur,
                        Lines: LineItemCorrections.DraftLines(d),
                        BusinessShare: d.BusinessShare
                    );
                }),
        ];
    }
}

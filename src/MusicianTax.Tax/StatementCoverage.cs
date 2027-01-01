using MusicianTax.Schema;

namespace MusicianTax.Tax;

/// <summary>
/// The days covered by the bank statements of an archive, and what that says about a
/// document for which reconciliation found no payment.
/// </summary>
public static class StatementCoverage
{
    /// <summary>Covered periods, merged and sorted; from the statement period, else the booking dates.</summary>
    public static IReadOnlyList<(DateOnly Start, DateOnly End)> Of(
        IEnumerable<DocumentFields> statements
    )
    {
        var periods = new List<(DateOnly Start, DateOnly End)>();
        foreach (var f in statements)
        {
            var dates = f
                .StatementLines.Select(l =>
                    l.BookingDate is FieldValue<DateOnly>.Present d ? d.Value : (DateOnly?)null
                )
                .Where(d => d is not null)
                .Select(d => d!.Value)
                .ToList();
            DateOnly? start =
                f.ServicePeriodStart is FieldValue<DateOnly>.Present s ? s.Value
                : dates.Count > 0 ? dates.Min()
                : null;
            DateOnly? end =
                f.ServicePeriodEnd is FieldValue<DateOnly>.Present e ? e.Value
                : dates.Count > 0 ? dates.Max()
                : null;
            if (start is { } a && end is { } b && a <= b)
            {
                periods.Add((a, b));
            }
        }

        var merged = new List<(DateOnly Start, DateOnly End)>();
        foreach (var p in periods.OrderBy(p => p.Start).ThenBy(p => p.End))
        {
            if (merged.Count > 0 && p.Start <= merged[^1].End.AddDays(1))
            {
                var last = merged[^1];
                merged[^1] = (last.Start, p.End > last.End ? p.End : last.End);
            }
            else
            {
                merged.Add(p);
            }
        }

        return merged;
    }

    /// <summary>Whether one covered period contains every day from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static bool Covers(
        IReadOnlyList<(DateOnly Start, DateOnly End)> coverage,
        DateOnly from,
        DateOnly to
    ) => coverage.Any(c => c.Start <= from && c.End >= to);

    /// <summary>
    /// The payment status of a document. Only invoices can be left unpaid: receipts are paid
    /// when issued, and statements of royalties, premiums or contributions are settled by the
    /// issuer. An invoice counts as <see cref="PaymentStatus.NotFound"/> when no payment was
    /// found and the statements cover every day from its date to the end of the tax year.
    /// A payment that was found but whose booking date was not read leaves the status
    /// <see cref="PaymentStatus.Unknown"/>: the document date stands in.
    /// </summary>
    public static PaymentStatus Status(
        string documentClass,
        DocumentFields fields,
        DateOnly? paymentDate,
        IReadOnlyList<(DateOnly Start, DateOnly End)> coverage,
        int taxYear,
        bool paymentFound = false
    )
    {
        if (paymentDate is not null)
        {
            return PaymentStatus.Paid;
        }

        if (paymentFound)
        {
            return PaymentStatus.Unknown;
        }

        if (
            documentClass == "invoice"
            && fields.DocumentDate is FieldValue<DateOnly>.Present d
            && d.Value.Year == taxYear
            && Covers(coverage, d.Value, new DateOnly(taxYear, 12, 31))
        )
        {
            return PaymentStatus.NotFound;
        }

        return PaymentStatus.Unknown;
    }
}

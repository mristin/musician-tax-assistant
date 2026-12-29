using System.Globalization;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Tax;

/// <summary>What is known about the payment of a document.</summary>
public enum PaymentStatus
{
    /// <summary>Nothing is known: the document date stands in for the payment date.</summary>
    Unknown,

    /// <summary>A payment was found; <see cref="DraftItem.PaymentDate"/> holds its date.</summary>
    Paid,

    /// <summary>
    /// No payment was found although the bank statements cover the time after the document:
    /// unpaid, or paid from another account. EÜR counts money received or paid, so the
    /// document is left out and listed for review.
    /// </summary>
    NotFound,
}

/// <summary>
/// What a tax draft needs of one document. Documents with an equal <c>Group</c> evidence
/// one transaction (§7.8); one of them is counted. <c>PaymentDate</c> comes from
/// reconciliation and is preferred over <c>DocumentDate</c>. <c>Reverses</c> marks a
/// cancellation (Storno), which is subtracted however its amounts are printed.
/// <c>PaidEur</c> is the EUR amount booked for a foreign-currency document, when known.
/// <c>Lines</c> are the document's line items when the user corrected them (D43); the
/// document is then split over their purposes and VAT rates. <c>BusinessShare</c> is the
/// share of business use in percent (0–100) that the user entered for an expense used
/// privately too (D48); null counts the whole document.
/// </summary>
public sealed record DraftItem(
    string Id,
    string Direction,
    string? Purpose,
    DateOnly? DocumentDate,
    DateOnly? PaymentDate,
    Money? Net,
    Money? Vat,
    Money? Gross,
    bool Reviewed,
    string Group,
    PaymentStatus Payment = PaymentStatus.Unknown,
    bool Reverses = false,
    Money? PaidEur = null,
    IReadOnlyList<DraftLine>? Lines = null,
    int? BusinessShare = null
);

/// <summary>Builds tax drafts (DESIGN.md §7.11.2). Pure: no I/O, no clock.</summary>
public static class TaxDraftBuilder
{
    /// <summary>Classes whose documents evidence a payment, and so may enter a draft.</summary>
    public static readonly IReadOnlySet<string> EvidenceClasses = new HashSet<string>(
        StringComparer.Ordinal
    )
    {
        "invoice",
        "receipt",
        "royalty_statement",
        "insurance",
        "administrative",
    };

    public static TaxDraft Build(
        TaxMapping mapping,
        IReadOnlyList<DraftItem> items,
        bool includeUnreviewed,
        ExchangeRateTable? rates = null
    )
    {
        rates ??= ExchangeRateTable.Empty;
        var excluded = new List<TaxExclusion>();
        var byDocument = new List<string>();
        var warnings = new List<string>();
        if (mapping.Status != "reviewed")
        {
            warnings.Add(
                "mapping_unreviewed: the totals must not be used until the mapping is reviewed"
            );
        }

        var totals = mapping.Positions.ToDictionary(
            p => p.Key,
            _ => (Net: 0L, Vat: 0L, Gross: 0L, Docs: new List<string>()),
            StringComparer.Ordinal
        );
        var vat = new SortedDictionary<(string, string), (long Net, long Vat)>();
        var contributions = new List<TaxContribution>();
        foreach (
            var group in items
                .GroupBy(i => i.Group, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
        )
        {
            // A degraded copy may be unreadable or misread where the original is not: among
            // equally reviewed copies, the best-read one is counted (amounts that agree with
            // each other, then any amounts, then a date; D38, D45).
            var ordered = group
                .OrderByDescending(i => i.Reviewed)
                .ThenByDescending(i => Readability(i, rates))
                .ThenByDescending(i => (i.PaymentDate ?? i.DocumentDate) is not null)
                .ThenBy(i => i.Id, StringComparer.Ordinal)
                .ToList();
            var item = ordered[0];
            foreach (var other in ordered.Skip(1))
            {
                excluded.Add(new TaxExclusion(other.Id, $"same transaction as {item.Id}"));
            }

            string? reason = null;
            var date = item.PaymentDate ?? item.DocumentDate;
            var amounts = Amounts(item, date, rates);
            if (item.Direction is not ("income" or "expense"))
            {
                reason = "neither income nor expense";
            }
            else if (!item.Reviewed && !includeUnreviewed)
            {
                reason = "not reviewed";
            }
            else if (item.Payment == PaymentStatus.NotFound && item.PaymentDate is null)
            {
                reason =
                    "no payment found on the bank statements (unpaid, or paid from another account)";
            }
            else if (date is null)
            {
                reason = "no date";
            }
            else if (date.Value.Year != mapping.TaxYear)
            {
                reason =
                    $"paid or dated in {date.Value.Year.ToString(CultureInfo.InvariantCulture)}";
            }
            else if (amounts is null)
            {
                reason = "no amount";
            }
            else if (amounts.Value.Currency != Currency.Eur)
            {
                reason =
                    $"amount in {amounts.Value.Currency.Code} (no exchange rate for {date.Value:yyyy-MM-dd}: run mtax fx fetch)";
            }

            TaxPosition? PositionOf(string? purpose) =>
                mapping.Positions.FirstOrDefault(p =>
                    p.Direction == item.Direction
                    && purpose is not null
                    && p.Purposes.Contains(purpose)
                );

            // Only the business share of an expense used privately too counts (D48): of the
            // net and the input VAT (Vorsteuer); below 10 % business use no input VAT at all
            // (§ 15 Abs. 1 Satz 2 UStG), the share of the gross then counts as the expense.
            var share = item.Direction == "expense" ? item.BusinessShare : null;
            var (countedNet, countedVat) = (amounts?.Net ?? 0, amounts?.Vat ?? 0);
            var noInputVat = false;
            if (reason is null && share is 0)
            {
                reason = "business share 0 % (private)";
            }
            else if (reason is null && share is { } percent and < 100)
            {
                (countedNet, countedVat, noInputVat) = BusinessPart(
                    countedNet,
                    countedVat,
                    percent
                );
            }

            // The document as one share, or split over the purposes and rates of the line
            // items the user corrected (D43).
            IReadOnlyList<DraftPart> parts =
            [
                new DraftPart(item.Purpose, null, countedNet, countedVat),
            ];
            if (reason is null && item.Lines is { Count: > 0 } lines)
            {
                parts = LineSplit.Split(
                    lines,
                    item.Purpose,
                    item.Net,
                    item.Gross,
                    countedNet,
                    countedVat,
                    out var mismatch
                );
                if (mismatch)
                {
                    warnings.Add($"lines_mismatch:{item.Id}");
                }

                if (noInputVat)
                {
                    // No VAT is deducted: the printed rates of the lines do not label the share.
                    parts = [.. parts.Select(p => p with { Rate = null })];
                }
            }

            if (reason is null && parts.Any(p => p.Purpose is null or "mixed" or "unknown"))
            {
                reason = "mixed or unknown purpose (split by hand)";
            }
            else if (reason is null && parts.All(p => PositionOf(p.Purpose) is null))
            {
                reason = $"no position for {parts[0].Purpose}";
            }

            if (reason is not null)
            {
                excluded.Add(new TaxExclusion(item.Id, reason));
                continue;
            }

            if (share is { } counted and < 100)
            {
                warnings.Add(
                    $"business_share:{item.Id}:{counted.ToString(CultureInfo.InvariantCulture)}"
                );
            }

            var (_, _, _, _, vatKnown, conversion) = amounts!.Value;
            if (item.PaymentDate is null)
            {
                byDocument.Add(item.Id);
            }

            if (!vatKnown)
            {
                warnings.Add($"vat_unknown:{item.Id}");
            }

            foreach (var part in parts)
            {
                if (PositionOf(part.Purpose) is not { } position)
                {
                    // A line for a purpose without a position (private, say) is left out.
                    warnings.Add($"line_no_position:{item.Id}:{part.Purpose}");
                    continue;
                }

                var (net, tax) = (part.Net, part.Vat);
                var gross = net + tax;
                var t = totals[position.Key];
                if (!t.Docs.Contains(item.Id))
                {
                    t.Docs.Add(item.Id);
                }

                totals[position.Key] = (t.Net + net, t.Vat + tax, t.Gross + gross, t.Docs);
                var side = item.Direction == "income" ? "output" : "input";
                var rate =
                    !vatKnown ? "unknown"
                    : part.Rate is { } printed ? printed
                    : tax == 0 ? "0%"
                    : Math.Abs((decimal)tax - (net * 0.19m)) <= 1 + (Math.Abs(net) / 1000m) ? "19%"
                    : Math.Abs((decimal)tax - (net * 0.07m)) <= 1 + (Math.Abs(net) / 1000m) ? "7%"
                    : "mixed";
                var v = vat.GetValueOrDefault((side, rate));
                vat[(side, rate)] = (v.Net + net, v.Vat + tax);
                contributions.Add(
                    new TaxContribution(
                        item.Id,
                        position.Key,
                        date!.Value,
                        net,
                        tax,
                        gross,
                        rate,
                        conversion
                    )
                );
            }
        }

        return new TaxDraft
        {
            MappingId = mapping.Id,
            MappingVersion = mapping.Version,
            MappingStatus = mapping.Status,
            TaxYear = mapping.TaxYear,
            Lines =
            [
                .. mapping.Positions.Select(p => new TaxLine(
                    p.Key,
                    p.Label,
                    totals[p.Key].Net,
                    totals[p.Key].Vat,
                    totals[p.Key].Gross,
                    totals[p.Key].Docs
                )),
            ],
            Vat =
            [
                .. vat.Select(kv => new VatLine(
                    kv.Key.Item1,
                    kv.Key.Item2,
                    kv.Value.Net,
                    kv.Value.Vat
                )),
            ],
            Contributions = contributions,
            Excluded = excluded,
            DatedByDocument = byDocument,
            Warnings = warnings,
        };
    }

    /// <summary>
    /// The business part of an expense's counted net and VAT at a business share of
    /// <paramref name="percent"/> (1–99), rounded half away from zero to the cent. Below 10 %
    /// the purchase cannot be assigned to the business for VAT (§ 15 Abs. 1 Satz 2 UStG): no
    /// input VAT counts, and the share of the gross (the VAT that cannot be deducted is part of
    /// the cost, § 9b Abs. 1 EStG) counts as net (D48).
    /// </summary>
    public static (long Net, long Vat, bool NoInputVat) BusinessPart(
        long net,
        long vat,
        int percent
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(percent, 100);
        static long Share(long amount, int percent) =>
            (long)Math.Round(amount * (decimal)percent / 100m, MidpointRounding.AwayFromZero);
        return percent < MinBusinessSharePercent
            ? (Share(net + vat, percent), 0, true)
            : (Share(net, percent), Share(vat, percent), false);
    }

    /// <summary>
    /// The least business use (percent) for which a purchase may be assigned to the business
    /// and its input VAT deducted (§ 15 Abs. 1 Satz 2 UStG).
    /// </summary>
    public const int MinBusinessSharePercent = 10;

    /// <summary>
    /// Net, VAT and gross in EUR minor units, signed: negative for a cancellation or a
    /// document printed with negative amounts. A foreign-currency document is converted with
    /// the EUR amount actually booked, else with the reference rate of <paramref name="date"/>;
    /// without either its currency stays foreign and it is excluded.
    /// </summary>
    private static (
        long Net,
        long Vat,
        long Gross,
        Currency Currency,
        bool VatKnown,
        string? Conversion
    )? Amounts(DraftItem i, DateOnly? date, ExchangeRateTable rates)
    {
        Money? net = i.Net,
            vat = i.Vat,
            gross = i.Gross;
        var c = (gross ?? net ?? vat)?.Currency;
        if (c is null || new[] { net, vat, gross }.Any(m => m is { } x && x.Currency != c))
        {
            return null;
        }

        var negative = i.Reverses || new[] { net, gross }.Any(m => m is { IsNegative: true });
        long Abs(Money m) => Math.Abs(m.Minor);
        (long Net, long Vat, long Gross, bool Known)? raw =
            net is { } n && vat is { } v ? (Abs(n), Abs(v), Abs(n) + Abs(v), true)
            : gross is { } g && vat is { } v2 ? (Abs(g) - Abs(v2), Abs(v2), Abs(g), true)
            : gross is { } g2 && net is { } n2 ? (Abs(n2), Abs(g2) - Abs(n2), Abs(g2), true)
            : gross is { } g3 ? (Abs(g3), 0, Abs(g3), false)
            : null;
        if (raw is not { } r)
        {
            return null;
        }

        if (r.Known && !PlausibleVat(r.Net, r.Vat))
        {
            // A VAT larger than any rate allows (a misread copy: 7,846 EUR on a 9.33 EUR
            // gross) is never counted: the gross counts with VAT unknown, which is flagged
            // for review (D45).
            var whole = gross is { } g4 ? Abs(g4) : Abs(net!.Value);
            r = (whole, 0, whole, false);
        }

        var currency = c;
        string? conversion = null;
        if (c != Currency.Eur)
        {
            decimal? factor = null;
            if (i.PaidEur is { } paid && paid.Currency == Currency.Eur && r.Gross != 0)
            {
                // The booked amount is what was really received or paid.
                factor = Math.Abs(paid.Minor) / (decimal)r.Gross;
                conversion = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{r.Gross / (decimal)c.MinorPerMajor:0.00} {c.Code} booked as {Math.Abs(paid.Minor) / 100m:0.00} EUR"
                );
            }
            else if (date is { } d && rates.Lookup(c, d) is { } rate)
            {
                factor = 100m / c.MinorPerMajor / rate.Rate;
                conversion =
                    ExchangeRateTable.Describe(c, rate.Rate, rate.Date) + ", " + rates.Source;
            }

            if (factor is { } f)
            {
                long Eur(long minor) => (long)Math.Round(minor * f, MidpointRounding.AwayFromZero);
                var eurGross = Eur(r.Gross);
                var eurVat = Eur(r.Vat);
                r = (eurGross - eurVat, eurVat, eurGross, r.Known);
                currency = Currency.Eur;
            }
        }

        var sign = negative ? -1 : 1;
        return (sign * r.Net, sign * r.Vat, sign * r.Gross, currency, r.Known, conversion);
    }

    /// <summary>The highest VAT rate a document may carry, in percent of the net (the EU maximum is 27 %).</summary>
    public const int MaxVatPercent = 30;

    /// <summary>
    /// Whether <paramref name="vat"/> (absolute minor units) is a VAT that
    /// <paramref name="net"/> can carry: not negative and at most <see cref="MaxVatPercent"/>
    /// of it, one cent of rounding allowed.
    /// </summary>
    public static bool PlausibleVat(long net, long vat) =>
        net >= 0 && vat >= 0 && vat * 100 <= (net * MaxVatPercent) + 100;

    /// <summary>
    /// How well a document's amounts were read: 2 if they can be counted and agree with each
    /// other (a plausible VAT; net + VAT = gross when all three were read), 1 if they can be
    /// counted, else 0.
    /// </summary>
    private static int Readability(DraftItem i, ExchangeRateTable rates)
    {
        if (Amounts(i, i.PaymentDate ?? i.DocumentDate, rates) is not { } a)
        {
            return 0;
        }

        var sums =
            i.Net is not { } n
            || i.Vat is not { } v
            || i.Gross is not { } g
            || n.Currency != g.Currency
            || v.Currency != g.Currency
            || Math.Abs(Math.Abs(n.Minor) + Math.Abs(v.Minor) - Math.Abs(g.Minor)) <= 1;
        return a.VatKnown && sums ? 2 : 1;
    }

    public static string ToMarkdown(TaxDraft d)
    {
        static string E(long minor) =>
            (minor / 100m).ToString("#,##0.00", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"# ENTWURF – Steuerjahr {d.TaxYear} – nicht zur Abgabe"
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Zuordnung `{d.MappingId}` Version {d.MappingVersion}, Status **{d.MappingStatus}**. Beträge in EUR. Eine Prüfung durch eine Steuerberaterin oder einen Steuerberater ersetzt dieser Entwurf nicht."
        );
        foreach (var w in d.Warnings.Where(w => w.StartsWith("mapping_", StringComparison.Ordinal)))
        {
            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"> **Warnung:** {w}");
        }

        sb.AppendLine();
        sb.AppendLine("| Position | Netto | USt | Brutto | Belege |");
        sb.AppendLine("|---|---:|---:|---:|---:|");
        foreach (var l in d.Lines)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {l.Label} | {E(l.Net)} | {E(l.Vat)} | {E(l.Gross)} | {l.Documents.Count} |"
            );
        }

        sb.AppendLine();
        sb.AppendLine("| Umsatzsteuer | Satz | Netto | Steuer |");
        sb.AppendLine("|---|---|---:|---:|");
        foreach (var v in d.Vat)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {(v.Side == "output" ? "Umsatzsteuer" : "Vorsteuer")} | {v.Rate} | {E(v.Net)} | {E(v.Vat)} |"
            );
        }

        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"{d.DatedByDocument.Count} Belege ohne gefundene Zahlung sind nach Belegdatum zugeordnet. {d.Excluded.Count} Belege sind nicht enthalten:"
        );
        sb.AppendLine();
        foreach (
            var g in d
                .Excluded.GroupBy(e =>
                    e.Reason.StartsWith("same transaction", StringComparison.Ordinal)
                        ? "same transaction as another document"
                        : e.Reason
                )
                .OrderBy(g => g.Key, StringComparer.Ordinal)
        )
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"- {g.Key}: {g.Count()}");
        }

        return sb.ToString();
    }
}

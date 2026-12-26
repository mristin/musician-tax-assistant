using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>An input line before totals are computed.</summary>
public sealed record LineInput(
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal VatRate,
    decimal DiscountRate
);

/// <summary>The computed totals of a document.</summary>
public sealed record Totals(
    IReadOnlyList<LineItem> Lines,
    IReadOnlyList<VatGroup> VatGroups,
    Money Net,
    Money Vat,
    Money Gross
);

/// <summary>
/// Computes line totals, VAT groups and document totals under a pricing mode and rounding
/// policy. Generators and validators share this code, so every printed total recomputes.
/// </summary>
public static class TransactionMath
{
    /// <summary>Compute all totals.</summary>
    public static Totals Compute(
        IReadOnlyList<LineInput> lines,
        PricingMode pricing,
        RoundingPolicy rounding,
        Currency currency,
        decimal documentDiscountRate = 0m
    )
    {
        if (
            rounding.Level == RoundingLevel.PerDocument
            && lines.Select(l => l.VatRate).Distinct().Count() > 1
        )
        {
            throw new ArgumentException(
                "Per-document rounding needs a single VAT rate.",
                nameof(rounding)
            );
        }

        var items = new List<LineItem>(lines.Count);
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            items.Add(
                new LineItem(
                    i + 1,
                    l.Description,
                    l.Quantity,
                    l.Unit,
                    l.UnitPrice,
                    l.VatRate,
                    l.DiscountRate,
                    LineTotal(l, currency, rounding.Mode)
                )
            );
        }

        var groups = new List<VatGroup>();
        foreach (var rateGroup in items.GroupBy(i => i.VatRate).OrderByDescending(g => g.Key))
        {
            var rate = rateGroup.Key;
            var lineSum = Money.Sum(rateGroup.Select(i => i.LineTotal), currency);
            var discounted = ApplyDiscount(lineSum, documentDiscountRate, rounding.Mode);
            Money net;
            Money vat;
            Money gross;
            if (pricing == PricingMode.Net)
            {
                net = discounted;
                vat =
                    rounding.Level == RoundingLevel.PerLine && documentDiscountRate == 0m
                        ? Money.Sum(
                            rateGroup.Select(i => VatOfNet(i.LineTotal, rate, rounding.Mode)),
                            currency
                        )
                        : VatOfNet(net, rate, rounding.Mode);
                gross = net + vat;
            }
            else
            {
                gross = discounted;
                vat =
                    rounding.Level == RoundingLevel.PerLine && documentDiscountRate == 0m
                        ? Money.Sum(
                            rateGroup.Select(i => VatOfGross(i.LineTotal, rate, rounding.Mode)),
                            currency
                        )
                        : VatOfGross(gross, rate, rounding.Mode);
                net = gross - vat;
            }

            groups.Add(new VatGroup(rate, net, vat, gross));
        }

        return new Totals(
            items,
            groups,
            Money.Sum(groups.Select(g => g.Net), currency),
            Money.Sum(groups.Select(g => g.Vat), currency),
            Money.Sum(groups.Select(g => g.Gross), currency)
        );
    }

    /// <summary>Quantity × unit price × (1 − discount), rounded to minor units.</summary>
    public static Money LineTotal(LineInput l, Currency currency, RoundingMode mode) =>
        Money.FromDecimal(l.Quantity * l.UnitPrice * (1m - l.DiscountRate), currency, mode);

    /// <summary>VAT on a net amount.</summary>
    public static Money VatOfNet(Money net, decimal rate, RoundingMode mode) =>
        Money.FromDecimal(net.ToDecimal() * rate, net.Currency, mode);

    /// <summary>VAT contained in a gross amount.</summary>
    public static Money VatOfGross(Money gross, decimal rate, RoundingMode mode) =>
        Money.FromDecimal(gross.ToDecimal() * rate / (1m + rate), gross.Currency, mode);

    private static Money ApplyDiscount(Money amount, decimal rate, RoundingMode mode) =>
        rate == 0m
            ? amount
            : Money.FromDecimal(amount.ToDecimal() * (1m - rate), amount.Currency, mode);

    /// <summary>Recompute the totals of a transaction and compare. Returns the problems found.</summary>
    public static IReadOnlyList<string> Verify(EconomicTransaction t)
    {
        var problems = new List<string>();
        Totals recomputed;
        try
        {
            recomputed = Compute(
                [
                    .. t.Lines.Select(l => new LineInput(
                        l.Description,
                        l.Quantity,
                        l.Unit,
                        l.UnitPrice,
                        l.VatRate,
                        l.DiscountRate
                    )),
                ],
                t.PricingMode,
                t.Rounding,
                t.Currency,
                t.DocumentDiscountRate
            );
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return [$"{t.Id}: cannot recompute: {e.Message}"];
        }

        for (var i = 0; i < t.Lines.Count; i++)
        {
            if (t.Lines[i].LineTotal != recomputed.Lines[i].LineTotal)
            {
                problems.Add(
                    $"{t.Id}: line {i + 1} total {t.Lines[i].LineTotal} != {recomputed.Lines[i].LineTotal}"
                );
            }
        }

        if (!t.VatGroups.SequenceEqual(recomputed.VatGroups))
        {
            problems.Add($"{t.Id}: VAT groups do not recompute");
        }

        if (
            t.NetTotal != recomputed.Net
            || t.VatTotal != recomputed.Vat
            || t.GrossTotal != recomputed.Gross
        )
        {
            problems.Add($"{t.Id}: totals do not recompute");
        }

        if (t.NetTotal + t.VatTotal != t.GrossTotal)
        {
            problems.Add($"{t.Id}: net + VAT != gross");
        }

        return problems;
    }
}

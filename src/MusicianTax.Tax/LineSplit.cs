using System.Globalization;
using MusicianTax.Schema;

namespace MusicianTax.Tax;

/// <summary>
/// One line item of a document whose lines the user corrected (D43): what it is for and
/// what it adds. <paramref name="Purpose"/> is the line's own purpose, or null for the
/// document's. <paramref name="Total"/> is the printed line total, net or gross like the
/// document's lines. <paramref name="VatRate"/> is a fraction (0.19), or null when no rate
/// is printed.
/// </summary>
public sealed record DraftLine(string? Purpose, Money Total, decimal? VatRate);

/// <summary>A share of a document's amounts: one purpose at one VAT rate (minor units, signed).</summary>
/// <param name="Purpose">The purpose of the lines in this share (the document's if they have none).</param>
/// <param name="Rate">The VAT rate label (<c>19%</c>, …), or null to infer it from the amounts.</param>
/// <param name="Net">The net amount of the share.</param>
/// <param name="Vat">The VAT of the share.</param>
public sealed record DraftPart(string? Purpose, string? Rate, long Net, long Vat);

/// <summary>
/// Line items against document totals (D43): whether the lines are net or gross, the VAT a
/// line carries, and how a document's amounts are split over its lines' purposes and
/// rates. Pure; used by the tax draft and by the line-item corrections of the archive.
/// </summary>
public static class LineSplit
{
    /// <summary>The tolerance of a sum of <paramref name="lines"/> rounded line totals: half a minor unit per line.</summary>
    public static long Tolerance(int lines) => (lines + 1) / 2;

    /// <summary>
    /// Whether the line totals are gross (true), net (false) or match neither total (null):
    /// their sum is compared with the net total first, then with the gross total.
    /// </summary>
    public static bool? IsGross(long sum, long? net, long? gross, int lines)
    {
        var tol = Tolerance(lines);
        if (net is { } n && Math.Abs(Math.Abs(sum) - Math.Abs(n)) <= tol)
        {
            return false;
        }

        if (gross is { } g && Math.Abs(Math.Abs(sum) - Math.Abs(g)) <= tol)
        {
            return true;
        }

        return null;
    }

    /// <summary>The VAT of a line total at <paramref name="rate"/>: on top of a net total, or contained in a gross one.</summary>
    public static long Vat(long total, decimal rate, bool gross) =>
        (long)
            Math.Round(
                gross ? total * rate / (1 + rate) : total * rate,
                MidpointRounding.AwayFromZero
            );

    /// <summary>The label of a rate in a tax draft: <c>19%</c>, <c>7%</c>, <c>0%</c>, <c>8.1%</c>.</summary>
    public static string RateLabel(decimal rate) =>
        (rate * 100m).ToString("0.##", CultureInfo.InvariantCulture) + "%";

    /// <summary>
    /// Splits <paramref name="net"/> and <paramref name="vat"/> (the document's amounts as
    /// counted) over the purposes and rates of its lines, in proportion to the lines, so
    /// that the shares add up to the document's amounts exactly. The net is shared by the
    /// lines' net amounts. The VAT is shared by the VAT each line carries when every line has
    /// a rate (each share then has its rate), else by the line totals (rates inferred).
    /// <paramref name="mismatch"/> tells whether the lines add up to neither the net nor the
    /// gross total; they are still used, as proportions.
    /// </summary>
    public static IReadOnlyList<DraftPart> Split(
        IReadOnlyList<DraftLine> lines,
        string? documentPurpose,
        Money? documentNet,
        Money? documentGross,
        long net,
        long vat,
        out bool mismatch
    )
    {
        ArgumentNullException.ThrowIfNull(lines);
        var sum = lines.Sum(l => l.Total.Minor);
        var basis = IsGross(sum, documentNet?.Minor, documentGross?.Minor, lines.Count);
        mismatch = basis is null;
        var gross = basis ?? (documentNet is null && documentGross is not null);
        var sign = sum < 0 ? -1 : 1;
        var allRated = lines.All(l => l.VatRate is not null);
        var groups = lines
            .Select(l =>
            {
                var total = sign * l.Total.Minor;
                var lineVat = l.VatRate is { } r ? Vat(total, r, gross) : 0;
                return (
                    Purpose: l.Purpose ?? documentPurpose,
                    Rate: allRated ? RateLabel(l.VatRate!.Value) : null,
                    Net: (decimal)(gross ? total - lineVat : total),
                    Vat: allRated ? lineVat : (decimal)total
                );
            })
            .GroupBy(x => (x.Purpose, x.Rate))
            .Select(g =>
                (g.Key.Purpose, g.Key.Rate, Net: g.Sum(x => x.Net), Vat: g.Sum(x => x.Vat))
            )
            .ToList();
        var netWeights = groups.Select(g => g.Net).ToList();
        var vatWeights = groups.Select(g => g.Vat).ToList();
        if (vatWeights.Sum() == 0)
        {
            vatWeights = netWeights;
        }

        var nets = Allocate(net, netWeights);
        var vats = Allocate(vat, vatWeights);
        return [.. groups.Select((g, i) => new DraftPart(g.Purpose, g.Rate, nets[i], vats[i]))];
    }

    /// <summary>
    /// <paramref name="total"/> in proportion to <paramref name="weights"/>, in whole minor
    /// units that add up to it exactly (largest remainder, ties to the first).
    /// </summary>
    public static long[] Allocate(long total, IReadOnlyList<decimal> weights)
    {
        ArgumentNullException.ThrowIfNull(weights);
        var result = new long[weights.Count];
        var sum = weights.Sum();
        if (weights.Count == 0)
        {
            return result;
        }

        if (sum == 0)
        {
            result[0] = total;
            return result;
        }

        var exact = weights.Select(w => total * w / sum).ToList();
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = (long)Math.Floor(exact[i]);
        }

        var rest = total - result.Sum();
        foreach (
            var i in Enumerable
                .Range(0, result.Length)
                .OrderByDescending(i => exact[i] - result[i])
                .ThenBy(i => i)
                .Take((int)Math.Min(rest, result.Length))
        )
        {
            result[i]++;
        }

        return result;
    }
}

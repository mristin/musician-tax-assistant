using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>
/// Fictional daily euro reference rates for a synthetic dataset: a deterministic random walk
/// per currency around a plausible level, on weekdays only (like the ECB's fixings). They are
/// not real rates and are never presented as such.
/// </summary>
public static class SyntheticRates
{
    private static readonly (Currency Currency, double Level, double DailyVolatility)[] Walks =
    [
        (Currency.Usd, 1.10, 0.0045),
        (Currency.Gbp, 0.86, 0.0030),
        (Currency.Chf, 0.94, 0.0030),
        (Currency.Jpy, 160.0, 0.0050),
    ];

    /// <summary>The table for <paramref name="year"/>, from 1 December of the year before to the end of the year.</summary>
    public static ExchangeRateSet For(ulong seed, int year)
    {
        var rng = Rng.For(seed, "exchange_rates");
        var levels = Walks.Select(w => w.Level * rng.Uniform(0.97, 1.03)).ToArray();
        var days = new List<DailyRates>();
        for (
            var d = new DateOnly(year - 1, 12, 1);
            d <= new DateOnly(year, 12, 31);
            d = d.AddDays(1)
        )
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            var rates = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
            for (var i = 0; i < Walks.Length; i++)
            {
                // Mean-reverting walk, so a year never drifts far from the level.
                var (currency, level, vol) = Walks[i];
                levels[i] *= Math.Exp(rng.Normal(0, vol) + (0.02 * Math.Log(level / levels[i])));
                rates[currency.Code] = Math.Round(
                    (decimal)levels[i],
                    currency.Exponent == 0 ? 2 : 4,
                    MidpointRounding.AwayFromZero
                );
            }

            days.Add(new DailyRates(d, rates));
        }

        return new ExchangeRateSet
        {
            Source = "synthetic (fictional rates of a generated dataset)",
            Days = days,
        };
    }
}

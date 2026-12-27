using System.Globalization;

namespace MusicianTax.Schema;

/// <summary>Reference rates of one day: units of each currency per 1 EUR.</summary>
public sealed record DailyRates(DateOnly Date, IReadOnlyDictionary<string, decimal> Rates);

/// <summary>
/// A local table of euro reference rates (<c>exchange-rates.json</c>). The application never
/// fetches rates by itself: <c>mtax fx fetch</c> fills this file on request, and a synthetic
/// dataset carries its own table.
/// </summary>
public sealed record ExchangeRateSet
{
    public string SchemaVersion { get; init; } = SchemaVersions.ExchangeRates;

    /// <summary>Where the rates come from (for the draft's notes and the ECB's attribution).</summary>
    public required string Source { get; init; }

    /// <summary>The day the rates were retrieved; null for synthetic tables.</summary>
    public DateOnly? RetrievedOn { get; init; }

    /// <summary>Days in ascending order; days without a fixing (weekends, holidays) are absent.</summary>
    public required IReadOnlyList<DailyRates> Days { get; init; }
}

/// <summary>Looks up and applies rates of an <see cref="ExchangeRateSet"/>. Pure.</summary>
public sealed class ExchangeRateTable
{
    /// <summary>How many days back a missing fixing may be taken from (weekends, holidays).</summary>
    public const int MaxDaysBack = 7;

    private readonly SortedList<DateOnly, IReadOnlyDictionary<string, decimal>> _days = [];

    public ExchangeRateTable(ExchangeRateSet set)
    {
        Source = set.Source;
        foreach (var d in set.Days)
        {
            _days[d.Date] = d.Rates;
        }
    }

    public string Source { get; }

    public static ExchangeRateTable Empty { get; } =
        new(new ExchangeRateSet { Source = "none", Days = [] });

    /// <summary>The rate for <paramref name="currency"/> on <paramref name="date"/> or the last fixing before it.</summary>
    public (decimal Rate, DateOnly Date)? Lookup(Currency currency, DateOnly date)
    {
        if (currency == Currency.Eur)
        {
            return (1m, date);
        }

        for (var back = 0; back <= MaxDaysBack; back++)
        {
            var day = date.AddDays(-back);
            if (
                _days.TryGetValue(day, out var rates)
                && rates.TryGetValue(currency.Code, out var rate)
                && rate > 0
            )
            {
                return (rate, day);
            }
        }

        return null;
    }

    /// <summary>Convert to EUR (half away from zero), or null if no rate is known.</summary>
    public Money? ToEur(Money amount, DateOnly date) =>
        Lookup(amount.Currency, date) is { } r ? Convert(amount, r.Rate) : null;

    /// <summary>Convert with a given rate (units of the currency per 1 EUR).</summary>
    public static Money Convert(Money amount, decimal rate) =>
        amount.Currency == Currency.Eur
            ? amount
            : Money.FromDecimal(amount.ToDecimal() / rate, Currency.Eur, RoundingMode.HalfUp);

    /// <summary>A rate for display: <c>1 EUR = 1.0832 USD</c>.</summary>
    public static string Describe(Currency currency, decimal rate, DateOnly date) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"1 EUR = {rate:0.####} {currency.Code} ({date:yyyy-MM-dd})"
        );
}

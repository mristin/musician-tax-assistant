using System.Globalization;
using MusicianTax.ExchangeRates;
using MusicianTax.Schema;

namespace MusicianTax.Cli;

/// <summary>
/// The <c>mtax fx</c> commands: the only command that uses the network is <c>fetch</c>, and
/// only when the user runs it (DESIGN.md D27).
/// </summary>
internal static class FxCommands
{
    /// <summary>Download ECB reference rates and merge them into a local table.</summary>
    public static int Fetch(Args a)
    {
        var outPath = a.Required("--out");
        var period = a.Optional("--period") ?? "90d";
        using var client = new EcbClient();
        var xml = period switch
        {
            "today" => client.DailyAsync().GetAwaiter().GetResult(),
            "90d" => client.NinetyDaysAsync().GetAwaiter().GetResult(),
            "all" => client.HistoryAsync().GetAwaiter().GetResult(),
            _ => throw new UsageException("--period must be today, 90d or all"),
        };
        var fetched = EcbRates.Parse(xml);
        var existing = File.Exists(outPath) ? Json.Read<ExchangeRateSet>(outPath) : null;
        var merged = EcbRates.Merge(existing, fetched, EcbClient.Today());
        File.WriteAllBytes(outPath, Json.ToBytes(merged));
        var last =
            fetched.Count > 0
                ? fetched[^1].Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                : "–";
        Console.WriteLine(
            $"{fetched.Count} days fetched (latest {last}), {merged.Days.Count} days in {outPath}. Source: {EcbRates.Source}."
        );
        return 0;
    }

    /// <summary>Show the rate used for a currency on a day, and optionally convert an amount.</summary>
    public static int Show(Args a)
    {
        var table = new ExchangeRateTable(Json.Read<ExchangeRateSet>(a.Positional(0)));
        var currency = Currency.FromCode(a.Required("--currency"));
        var date = DateOnly.ParseExact(
            a.Required("--date"),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture
        );
        if (table.Lookup(currency, date) is not { } r)
        {
            Console.Error.WriteLine(
                $"No rate for {currency.Code} on {date:yyyy-MM-dd} or the {ExchangeRateTable.MaxDaysBack} days before."
            );
            return 1;
        }

        Console.WriteLine(ExchangeRateTable.Describe(currency, r.Rate, r.Date));
        if (a.Optional("--amount") is { } amount)
        {
            var money = Money.FromDecimal(
                decimal.Parse(amount, CultureInfo.InvariantCulture),
                currency,
                RoundingMode.HalfUp
            );
            var eur = ExchangeRateTable.Convert(money, r.Rate);
            Console.WriteLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{money.ToDecimal():0.00} {currency.Code} = {eur.ToDecimal():0.00} EUR"
                )
            );
        }

        return 0;
    }
}

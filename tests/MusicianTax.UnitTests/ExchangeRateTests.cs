using MusicianTax.ExchangeRates;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.UnitTests;

public class ExchangeRateTests
{
    private const string Daily = """
        <?xml version="1.0" encoding="UTF-8"?>
        <gesmes:Envelope xmlns:gesmes="http://www.gesmes.org/xml/2002-08-01" xmlns="http://www.ecb.int/vocabulary/2002-08-01/eurofxref">
          <gesmes:subject>Reference rates</gesmes:subject>
          <Cube>
            <Cube time="2026-12-24">
              <Cube currency="USD" rate="1.0695"/>
              <Cube currency="JPY" rate="161.42"/>
              <Cube currency="GBP" rate="0.8412"/>
            </Cube>
            <Cube time="2026-12-23">
              <Cube currency="USD" rate="1.0710"/>
            </Cube>
          </Cube>
        </gesmes:Envelope>
        """;

    [Fact]
    public void Ecb_xml_is_parsed_in_date_order()
    {
        var days = EcbRates.Parse(Daily);
        Assert.Equal(
            [new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)],
            days.Select(d => d.Date)
        );
        Assert.Equal(1.0695m, days[1].Rates["USD"]);
        Assert.Equal(161.42m, days[1].Rates["JPY"]);
    }

    [Fact]
    public void Merge_keeps_older_days_and_attributes_the_ecb()
    {
        var old = new ExchangeRateSet
        {
            Source = "x",
            Days =
            [
                new DailyRates(
                    new DateOnly(2026, 1, 2),
                    new Dictionary<string, decimal> { ["USD"] = 1.1m }
                ),
            ],
        };
        var merged = EcbRates.Merge(old, EcbRates.Parse(Daily), new DateOnly(2026, 12, 27));
        Assert.Equal(3, merged.Days.Count);
        Assert.Equal(EcbRates.Source, merged.Source);
        Assert.Equal(new DateOnly(2026, 12, 27), merged.RetrievedOn);
    }

    [Fact]
    public void Lookup_falls_back_to_the_last_fixing_and_converts_half_up()
    {
        var table = new ExchangeRateTable(
            new ExchangeRateSet { Source = "t", Days = EcbRates.Parse(Daily) }
        );
        // 26 December has no fixing: the 24th is used.
        var (rate, day) = table.Lookup(Currency.Usd, new DateOnly(2026, 12, 26))!.Value;
        Assert.Equal((1.0695m, new DateOnly(2026, 12, 24)), (rate, day));
        Assert.Equal(
            new Money(9257, Currency.Eur),
            table.ToEur(new Money(9900, Currency.Usd), new DateOnly(2026, 12, 26))
        );
        Assert.Null(table.Lookup(Currency.Chf, new DateOnly(2026, 12, 24)));
        Assert.Null(table.Lookup(Currency.Usd, new DateOnly(2027, 1, 10)));
    }

    [Fact]
    public void Synthetic_rates_are_deterministic_weekday_fixings()
    {
        var a = SyntheticRates.For(7, 2026);
        var b = SyntheticRates.For(7, 2026);
        Assert.Equal(Json.ToBytes(a), Json.ToBytes(b));
        Assert.DoesNotContain(a.Days, d =>
            d.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday
        );
        Assert.All(a.Days, d => Assert.InRange(d.Rates["USD"], 0.9m, 1.35m));
    }
}

using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class MoneyTests
{
    [Fact]
    public void Adding_different_currencies_throws()
    {
        var a = new Money(100, Currency.Eur);
        var b = new Money(100, Currency.Usd);
        Assert.Throws<InvalidOperationException>(() => a + b);
    }

    [Theory]
    [InlineData("2.345", RoundingMode.HalfUp, 235)]
    [InlineData("2.345", RoundingMode.HalfEven, 234)]
    [InlineData("2.355", RoundingMode.HalfEven, 236)]
    [InlineData("-2.345", RoundingMode.HalfUp, -235)]
    public void Rounding_to_minor_units_follows_the_mode(
        string major,
        RoundingMode mode,
        long expected
    )
    {
        var value = decimal.Parse(major, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(expected, Money.FromDecimal(value, Currency.Eur, mode).Minor);
    }

    [Fact]
    public void Zero_decimal_currency_has_no_minor_units()
    {
        Assert.Equal(1235, Money.FromDecimal(1234.5m, Currency.Jpy, RoundingMode.HalfUp).Minor);
        Assert.Equal("1235 JPY", new Money(1235, Currency.Jpy).ToString());
    }

    [Fact]
    public void Exact_rejects_sub_minor_amounts()
    {
        Assert.Throws<ArgumentException>(() => Money.Exact(1.005m, Currency.Eur));
        Assert.Equal(100, Money.Exact(1m, Currency.Eur).Minor);
    }

    [Fact]
    public void ToString_is_culture_independent() =>
        Assert.Equal("273.70 EUR", new Money(27370, Currency.Eur).ToString());

    [Property]
    public Property Addition_is_commutative_and_has_an_inverse(int a, int b)
    {
        var x = new Money(a, Currency.Eur);
        var y = new Money(b, Currency.Eur);
        return ((x + y) == (y + x) && (x + y - y) == x).ToProperty();
    }

    [Property]
    public Property Decimal_round_trip_is_exact(long minor)
    {
        var m = new Money(minor % 1_000_000_000_000, Currency.Eur);
        return (Money.Exact(m.ToDecimal(), Currency.Eur) == m).ToProperty();
    }
}

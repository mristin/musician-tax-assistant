using System.Globalization;
using System.Text.Json.Serialization;

namespace MusicianTax.Schema;

/// <summary>
/// An amount of money in integer minor units (e.g. cents) of a currency. Arithmetic between
/// different currencies throws; there are no implicit conversions.
/// </summary>
public readonly record struct Money(long Minor, Currency Currency) : IComparable<Money>
{
    /// <summary>Zero in <paramref name="currency"/>.</summary>
    public static Money Zero(Currency currency) => new(0, currency);

    /// <summary>The amount in major units, exactly.</summary>
    public decimal ToDecimal() => (decimal)Minor / Currency.MinorPerMajor;

    /// <summary>Convert a major-unit amount to minor units with the given rounding.</summary>
    public static Money FromDecimal(decimal major, Currency currency, RoundingMode mode) =>
        new(Rounding.ToMinor(major, currency, mode), currency);

    /// <summary>Create money from a major-unit amount that must already be exact in minor units.</summary>
    /// <exception cref="ArgumentException">The amount has more decimals than the currency allows.</exception>
    public static Money Exact(decimal major, Currency currency)
    {
        var scaled = major * currency.MinorPerMajor;
        if (scaled != decimal.Truncate(scaled))
        {
            throw new ArgumentException(
                $"{major.ToString(CultureInfo.InvariantCulture)} is not exact in {currency.Code}.",
                nameof(major)
            );
        }

        return new Money((long)scaled, currency);
    }

    [JsonIgnore]
    public bool IsZero => Minor == 0;

    [JsonIgnore]
    public bool IsNegative => Minor < 0;

    public Money Negate() => this with { Minor = -Minor };

    public Money Abs() => this with { Minor = Math.Abs(Minor) };

    public static Money operator +(Money a, Money b)
    {
        EnsureSameCurrency(a, b);
        return new Money(checked(a.Minor + b.Minor), a.Currency);
    }

    public static Money operator -(Money a, Money b)
    {
        EnsureSameCurrency(a, b);
        return new Money(checked(a.Minor - b.Minor), a.Currency);
    }

    public static Money operator -(Money a) => a.Negate();

    public static bool operator <(Money a, Money b) => a.CompareTo(b) < 0;

    public static bool operator >(Money a, Money b) => a.CompareTo(b) > 0;

    public static bool operator <=(Money a, Money b) => a.CompareTo(b) <= 0;

    public static bool operator >=(Money a, Money b) => a.CompareTo(b) >= 0;

    public int CompareTo(Money other)
    {
        EnsureSameCurrency(this, other);
        return Minor.CompareTo(other.Minor);
    }

    /// <summary>Sum a sequence of amounts in <paramref name="currency"/>.</summary>
    public static Money Sum(IEnumerable<Money> amounts, Currency currency)
    {
        var total = Zero(currency);
        foreach (var amount in amounts)
        {
            total += amount;
        }

        return total;
    }

    /// <summary>A canonical, culture-independent representation, e.g. <c>273.70 EUR</c>.</summary>
    public override string ToString() =>
        ToDecimal()
            .ToString(
                "F" + Currency.Exponent.ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture
            )
        + " "
        + Currency.Code;

    private static void EnsureSameCurrency(Money a, Money b)
    {
        if (a.Currency != b.Currency)
        {
            throw new InvalidOperationException(
                $"Cannot combine amounts in {a.Currency.Code} and {b.Currency.Code}."
            );
        }
    }
}

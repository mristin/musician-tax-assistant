namespace MusicianTax.Schema;

/// <summary>How a value exactly between two minor units is rounded.</summary>
public enum RoundingMode
{
    /// <summary>Away from zero (kaufmännisches Runden).</summary>
    HalfUp,

    /// <summary>To the even neighbour (banker's rounding).</summary>
    HalfEven,
}

/// <summary>Where VAT is rounded on a document.</summary>
public enum RoundingLevel
{
    /// <summary>VAT is computed and rounded on every line, then summed.</summary>
    PerLine,

    /// <summary>VAT is computed on the net sum of each rate group and rounded once per group.</summary>
    PerVatGroup,

    /// <summary>A single rate on the whole document, rounded once.</summary>
    PerDocument,
}

/// <summary>
/// The rounding policy of a document. It is stored with the document, so validators can
/// recompute every total exactly.
/// </summary>
public sealed record RoundingPolicy(RoundingMode Mode, RoundingLevel Level)
{
    /// <summary>The most common German policy: half up, per VAT group.</summary>
    public static readonly RoundingPolicy Default = new(
        RoundingMode.HalfUp,
        RoundingLevel.PerVatGroup
    );
}

/// <summary>Rounding helpers over <see cref="decimal"/>.</summary>
public static class Rounding
{
    /// <summary>Round a major-unit amount to whole minor units.</summary>
    public static long ToMinor(decimal major, Currency currency, RoundingMode mode)
    {
        var scaled = major * currency.MinorPerMajor;
        return (long)Math.Round(scaled, 0, ToMidpoint(mode));
    }

    /// <summary>Round to <paramref name="decimals"/> decimal places.</summary>
    public static decimal Round(decimal value, int decimals, RoundingMode mode) =>
        Math.Round(value, decimals, ToMidpoint(mode));

    /// <summary>The <see cref="MidpointRounding"/> for a <see cref="RoundingMode"/>.</summary>
    public static MidpointRounding ToMidpoint(RoundingMode mode) =>
        mode switch
        {
            RoundingMode.HalfUp => MidpointRounding.AwayFromZero,
            RoundingMode.HalfEven => MidpointRounding.ToEven,
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, null),
        };
}

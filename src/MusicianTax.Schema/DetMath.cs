namespace MusicianTax.Schema;

/// <summary>
/// Transcendental functions built from IEEE-754 basic operations only (+, −, ×, ÷, √), so
/// that results are bit-identical on every platform. <see cref="Math.Sin(double)"/> and
/// friends call the platform's C library, whose last bit can differ between Windows,
/// Linux and macOS; that would break byte-identical JSON outputs (DESIGN.md §5.3).
/// </summary>
public static class DetMath
{
    private const double TwoPi = 2 * Math.PI;
    private const double Ln2 = 0.6931471805599453;

    /// <summary>Sine, for |x| up to a few thousand radians.</summary>
    public static double Sin(double x)
    {
        // Reduce to [-π, π].
        var k = Math.Floor((x + Math.PI) / TwoPi);
        var r = x - (k * TwoPi);
        if (r > Math.PI)
        {
            r -= TwoPi;
        }

        // Further reduce to [-π/2, π/2] using sin(π - r) = sin(r).
        if (r > Math.PI / 2)
        {
            r = Math.PI - r;
        }
        else if (r < -Math.PI / 2)
        {
            r = -Math.PI - r;
        }

        // Taylor series; 12 terms are ample on [-π/2, π/2].
        var term = r;
        var sum = r;
        var r2 = r * r;
        for (var n = 1; n < 12; n++)
        {
            term *= -r2 / ((2 * n) * ((2 * n) + 1));
            sum += term;
        }

        return sum;
    }

    /// <summary>Cosine.</summary>
    public static double Cos(double x) => Sin(x + (Math.PI / 2));

    /// <summary>e^x.</summary>
    public static double Exp(double x)
    {
        // x = k ln2 + r, |r| <= ln2/2.
        var k = Math.Round(x / Ln2, MidpointRounding.ToEven);
        var r = x - (k * Ln2);
        var term = 1.0;
        var sum = 1.0;
        for (var n = 1; n < 20; n++)
        {
            term *= r / n;
            sum += term;
        }

        return Math.ScaleB(sum, (int)k);
    }

    /// <summary>Natural logarithm of a positive number.</summary>
    public static double Log(double x)
    {
        if (x <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Log of a non-positive number.");
        }

        // x = m 2^e with m in [1, 2).
        var e = Math.ILogB(x);
        var m = Math.ScaleB(x, -e);
        if (m > Math.Sqrt(2))
        {
            m /= 2;
            e++;
        }

        // ln(m) = 2 atanh((m-1)/(m+1)).
        var s = (m - 1) / (m + 1);
        var s2 = s * s;
        var term = s;
        var sum = 0.0;
        for (var n = 0; n < 30; n++)
        {
            sum += term / ((2 * n) + 1);
            term *= s2;
        }

        return (2 * sum) + (e * Ln2);
    }
}

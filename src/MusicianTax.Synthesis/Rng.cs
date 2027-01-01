using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>
/// PCG64 (XSL-RR 128/64) with hierarchical, order-independent streams:
/// <c>Rng.For(seed, "world/17/txn/42")</c> derives a stream by hashing the path.
/// The framework's built-in random number generator is not used, because its algorithm may change between .NET
/// versions. Only IEEE basic operations are used, so draws are identical on every platform.
/// </summary>
public sealed class Rng
{
    private static readonly UInt128 Multiplier = new(0x2360ED051FC65DA4UL, 0x4385DF649FCCF645UL);

    private UInt128 _state;
    private readonly UInt128 _increment;

    private Rng(UInt128 initState, UInt128 initSeq)
    {
        _increment = (initSeq << 1) | 1;
        _state = 0;
        Step();
        _state += initState;
        Step();
    }

    /// <summary>The root seed.</summary>
    public ulong Seed { get; private init; }

    /// <summary>The path of this stream.</summary>
    public string Path { get; private init; } = "";

    /// <summary>Derive the stream for <paramref name="path"/> under <paramref name="seed"/>.</summary>
    public static Rng For(ulong seed, string path)
    {
        var pathBytes = Encoding.UTF8.GetBytes(path);
        var input = new byte[8 + pathBytes.Length];
        BinaryPrimitives.WriteUInt64LittleEndian(input, seed);
        pathBytes.CopyTo(input, 8);
        var hash = SHA256.HashData(input);
        var s = new UInt128(
            BinaryPrimitives.ReadUInt64LittleEndian(hash.AsSpan(0, 8)),
            BinaryPrimitives.ReadUInt64LittleEndian(hash.AsSpan(8, 8))
        );
        var q = new UInt128(
            BinaryPrimitives.ReadUInt64LittleEndian(hash.AsSpan(16, 8)),
            BinaryPrimitives.ReadUInt64LittleEndian(hash.AsSpan(24, 8))
        );
        return new Rng(s, q) { Seed = seed, Path = path };
    }

    /// <summary>A child stream: <c>this.Path + "/" + name</c>.</summary>
    public Rng Child(string name) => For(Seed, Path.Length == 0 ? name : Path + "/" + name);

    public ulong NextUInt64()
    {
        var old = _state;
        Step();
        var hi = (ulong)(old >> 64);
        var lo = (ulong)old;
        var rot = (int)(old >> 122);
        var xored = hi ^ lo;
        return (xored >> rot) | (xored << ((-rot) & 63));
    }

    /// <summary>Uniform in [0, <paramref name="maxExclusive"/>), unbiased (Lemire).</summary>
    public int NextInt(int maxExclusive)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExclusive);

        var range = (ulong)maxExclusive;
        var threshold = (0UL - range) % range;
        while (true)
        {
            var r = NextUInt64();
            var m = Math.BigMul(r, range, out var low);
            if (low >= threshold)
            {
                return (int)m;
            }
        }
    }

    /// <summary>Uniform in [<paramref name="min"/>, <paramref name="maxInclusive"/>].</summary>
    public int Between(int min, int maxInclusive) => min + NextInt(maxInclusive - min + 1);

    /// <summary>Uniform in [0, 1) with 53 bits.</summary>
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

    /// <summary>Uniform in [<paramref name="a"/>, <paramref name="b"/>).</summary>
    public double Uniform(double a, double b) => a + ((b - a) * NextDouble());

    /// <summary>True with probability <paramref name="p"/>.</summary>
    public bool Chance(double p) => NextDouble() < p;

    /// <summary>An approximately normal draw (Irwin–Hall, 12 uniforms; arithmetic only).</summary>
    public double Normal(double mean, double stdDev)
    {
        double s = 0;
        for (var i = 0; i < 12; i++)
        {
            s += NextDouble();
        }

        return mean + ((s - 6) * stdDev);
    }

    /// <summary>A log-uniform draw in [<paramref name="a"/>, <paramref name="b"/>).</summary>
    public double LogUniform(double a, double b) =>
        DetMath.Exp(Uniform(DetMath.Log(a), DetMath.Log(b)));

    /// <summary>A price in major units with two decimals, log-uniform, often ending in ,90/,99/,00.</summary>
    public decimal Price(double min, double max)
    {
        var v = LogUniform(min, max);
        var whole = (long)Math.Floor(v);
        var cents = Pick<int>([0, 0, 50, 90, 95, 99, NextInt(100)]);
        if (whole < 1)
        {
            return Math.Max(0.1m, (decimal)Math.Round(v, 2, MidpointRounding.ToEven));
        }

        return whole + (cents / 100m);
    }

    public T Pick<T>(IReadOnlyList<T> items) =>
        items.Count == 0
            ? throw new ArgumentException("Empty list.", nameof(items))
            : items[NextInt(items.Count)];

    /// <summary>Pick with weights (need not sum to 1).</summary>
    public T Weighted<T>(IReadOnlyList<(T Item, double Weight)> items)
    {
        var total = items.Sum(i => i.Weight);
        var r = NextDouble() * total;
        foreach (var (item, weight) in items)
        {
            r -= weight;
            if (r < 0)
            {
                return item;
            }
        }

        return items[^1].Item;
    }

    /// <summary>A shuffled copy (Fisher–Yates).</summary>
    public List<T> Shuffled<T>(IEnumerable<T> items)
    {
        var list = items.ToList();
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = NextInt(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }

        return list;
    }

    /// <summary><paramref name="count"/> distinct items.</summary>
    public List<T> Sample<T>(IReadOnlyList<T> items, int count) => [.. Shuffled(items).Take(count)];

    /// <summary>A string of random digits.</summary>
    public string Digits(int count)
    {
        var sb = new StringBuilder(count);
        for (var i = 0; i < count; i++)
        {
            sb.Append((char)('0' + NextInt(10)));
        }

        return sb.ToString();
    }

    /// <summary>A string of random upper-case letters.</summary>
    public string Letters(int count)
    {
        var sb = new StringBuilder(count);
        for (var i = 0; i < count; i++)
        {
            sb.Append((char)('A' + NextInt(26)));
        }

        return sb.ToString();
    }

    private void Step() => _state = unchecked((_state * Multiplier) + _increment);
}

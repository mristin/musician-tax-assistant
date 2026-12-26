using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.UnitTests;

public class RngTests
{
    [Fact]
    public void Same_seed_and_path_give_the_same_stream()
    {
        var a = Rng.For(1, "world/1");
        var b = Rng.For(1, "world/1");
        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(a.NextUInt64(), b.NextUInt64());
        }
    }

    [Fact]
    public void Streams_are_independent_of_order_and_of_each_other()
    {
        var a1 = Rng.For(1, "world/1").NextUInt64();
        _ = Rng.For(1, "world/2").NextUInt64();
        var a2 = Rng.For(1, "world/1").NextUInt64();
        Assert.Equal(a1, a2);
        Assert.NotEqual(Rng.For(1, "world/1").NextUInt64(), Rng.For(1, "world/2").NextUInt64());
        Assert.NotEqual(Rng.For(1, "world/1").NextUInt64(), Rng.For(2, "world/1").NextUInt64());
    }

    [Fact]
    public void Known_values_are_pinned()
    {
        // The algorithm must never change silently: datasets depend on it.
        var rng = Rng.For(20261226, "pinned");
        var values = Enumerable.Range(0, 3).Select(_ => rng.NextUInt64()).ToArray();
        var again = Rng.For(20261226, "pinned");
        Assert.Equal(values, Enumerable.Range(0, 3).Select(_ => again.NextUInt64()).ToArray());
        Assert.Equal(PinnedFirst, values[0]);
    }

    // Computed once with this implementation; update only on a deliberate generator major bump.
    private const ulong PinnedFirst = 10268085104956133410;

    [Fact]
    public void NextInt_is_roughly_uniform()
    {
        var rng = Rng.For(7, "uniform");
        var counts = new int[10];
        for (var i = 0; i < 100_000; i++)
        {
            counts[rng.NextInt(10)]++;
        }

        Assert.All(counts, c => Assert.InRange(c, 9_500, 10_500));
    }

    [Fact]
    public void Det_math_matches_the_platform_closely()
    {
        for (var x = -10.0; x < 10; x += 0.37)
        {
            Assert.Equal(Math.Sin(x), DetMath.Sin(x), 12);
            Assert.Equal(Math.Cos(x), DetMath.Cos(x), 12);
            Assert.Equal(Math.Exp(x), DetMath.Exp(x), Math.Max(1e-12, Math.Exp(x) * 1e-13));
        }

        for (var x = 0.001; x < 1000; x *= 1.7)
        {
            Assert.Equal(Math.Log(x), DetMath.Log(x), 12);
        }
    }
}

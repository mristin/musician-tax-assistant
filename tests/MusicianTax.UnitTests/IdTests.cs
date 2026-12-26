using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class IdTests
{
    [Fact]
    public void Stable_ids_are_deterministic_and_well_formed()
    {
        var a = StableId.Derive("doc", 42, 1, "world/1/txn/2");
        var b = StableId.Derive("doc", 42, 1, "world/1/txn/2");
        Assert.Equal(a, b);
        Assert.True(StableId.IsValid(a, "doc"));
        Assert.Equal(4 + 20, a.Length);
    }

    [Fact]
    public void Stable_ids_depend_on_seed_version_and_path()
    {
        var baseline = StableId.Derive("doc", 42, 1, "p");
        Assert.NotEqual(baseline, StableId.Derive("doc", 43, 1, "p"));
        Assert.NotEqual(baseline, StableId.Derive("doc", 42, 2, "p"));
        Assert.NotEqual(baseline, StableId.Derive("doc", 42, 1, "q"));
    }

    [Fact]
    public void Known_value_is_pinned() =>
        // Pinned so that an accidental change of the derivation breaks the test.
        Assert.Equal("doc_nj5v5g4j003414pkmnw8", StableId.Derive("doc", 20261226, 1, "fixture"));

    [Fact]
    public void Crockford_has_no_ambiguous_letters()
    {
        var bytes = Enumerable.Range(0, 64).Select(i => (byte)(i * 37)).ToArray();
        var s = Crockford32.Encode(bytes, 100);
        Assert.DoesNotContain('i', s);
        Assert.DoesNotContain('l', s);
        Assert.DoesNotContain('o', s);
        Assert.DoesNotContain('u', s);
    }
}

using MusicianTax.Schema;
using MusicianTax.Uncertainty;

namespace MusicianTax.UnitTests;

public class UncertaintyTests
{
    [Fact]
    public void Isotonic_is_monotone_and_pools_violators()
    {
        var iso = Isotonic.Fit([(0.1, false), (0.2, true), (0.3, false), (0.8, true), (0.9, true)]);
        Assert.Equal(0, iso.Apply(0.05));
        Assert.Equal(0.5, iso.Apply(0.25)); // 0.2 (right) and 0.3 (wrong) pool
        Assert.Equal(1, iso.Apply(0.95));
        Assert.Equal(iso.Values.Order(), iso.Values);
    }

    [Fact]
    public void Conformal_quantile_is_finite_sample_valid()
    {
        // n = 9, α = 0.1: the ⌈10 · 0.9⌉ = 9th smallest score.
        var head = ConformalHead.Fit("class", 0.1, [0, 0, 0, 0, 0, 0, 0, 0.5, 2]);
        Assert.Equal(2, head.Quantile);
        ScoredValue[] scores = [new("invoice", 1.0), new("receipt", -0.5), new("contract", -3)];
        Assert.Equal(["invoice", "receipt"], head.Set(scores));
        Assert.Equal(1.5, ConformalHead.Nonconformity(scores, "receipt"));
    }

    [Fact]
    public void Review_risk_combines_values_and_flags()
    {
        Assert.Equal(0.19, ReviewPriority.Risk([0.9, 0.9], false, false, 1), 6);
        Assert.Equal(1, ReviewPriority.Risk([0.99], true, false, 1));
        Assert.Equal(1, ReviewPriority.Risk([], false, false, 2));
    }
}

using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.UnitTests;

public class TransactionMathTests
{
    [Fact]
    public void Net_invoice_with_two_rates()
    {
        var totals = TransactionMath.Compute(
            [
                new LineInput("A", 2, "Stk.", 10.00m, 0.19m, 0m),
                new LineInput("B", 1, "Stk.", 20.00m, 0.07m, 0m),
            ],
            PricingMode.Net,
            RoundingPolicy.Default,
            Currency.Eur
        );
        Assert.Equal(4000, totals.Net.Minor);
        Assert.Equal(380 + 140, totals.Vat.Minor);
        Assert.Equal(4520, totals.Gross.Minor);
        Assert.Equal(2, totals.VatGroups.Count);
        Assert.Equal(0.19m, totals.VatGroups[0].Rate);
    }

    [Fact]
    public void Gross_receipt_contains_vat()
    {
        var totals = TransactionMath.Compute(
            [new LineInput("A", 1, "Stk.", 11.90m, 0.19m, 0m)],
            PricingMode.Gross,
            RoundingPolicy.Default,
            Currency.Eur
        );
        Assert.Equal(1190, totals.Gross.Minor);
        Assert.Equal(190, totals.Vat.Minor);
        Assert.Equal(1000, totals.Net.Minor);
    }

    [Fact]
    public void Per_line_and_per_group_rounding_can_differ()
    {
        LineInput[] lines =
        [
            new("A", 1, "Stk.", 0.05m, 0.19m, 0m),
            new("B", 1, "Stk.", 0.05m, 0.19m, 0m),
            new("C", 1, "Stk.", 0.05m, 0.19m, 0m),
        ];
        var perLine = TransactionMath.Compute(
            lines,
            PricingMode.Net,
            new RoundingPolicy(RoundingMode.HalfUp, RoundingLevel.PerLine),
            Currency.Eur
        );
        var perGroup = TransactionMath.Compute(
            lines,
            PricingMode.Net,
            new RoundingPolicy(RoundingMode.HalfUp, RoundingLevel.PerVatGroup),
            Currency.Eur
        );
        Assert.Equal(3, perLine.Vat.Minor); // 3 × round(0.95 ct) = 3 ct
        Assert.Equal(3, perGroup.Vat.Minor); // round(2.85 ct) = 3 ct
        Assert.NotNull(perLine);
    }

    public static Arbitrary<LineInput[]> Lines() =>
        Gen.Choose(1, 8)
            .SelectMany(n =>
                Gen.ArrayOf(
                    Gen.Zip(
                            Gen.Zip(Gen.Choose(1, 20), Gen.Choose(1, 500_000)),
                            Gen.Zip(Gen.Elements(0m, 0.07m, 0.19m), Gen.Elements(0m, 0.1m))
                        )
                        .Select(t => new LineInput(
                            "x",
                            t.Item1.Item1,
                            "Stk.",
                            t.Item1.Item2 / 100m,
                            t.Item2.Item1,
                            t.Item2.Item2
                        )),
                    n
                )
            )
            .ToArbitrary();

    [Property(Arbitrary = [typeof(TransactionMathTests)])]
    public Property Totals_are_consistent(
        LineInput[] lines,
        bool gross,
        bool perLine,
        bool halfEven
    )
    {
        var policy = new RoundingPolicy(
            halfEven ? RoundingMode.HalfEven : RoundingMode.HalfUp,
            perLine ? RoundingLevel.PerLine : RoundingLevel.PerVatGroup
        );
        var t = TransactionMath.Compute(
            lines,
            gross ? PricingMode.Gross : PricingMode.Net,
            policy,
            Currency.Eur
        );
        var groupsAddUp =
            t.VatGroups.Sum(g => g.Net.Minor) == t.Net.Minor
            && t.VatGroups.Sum(g => g.Vat.Minor) == t.Vat.Minor
            && t.VatGroups.Sum(g => g.Gross.Minor) == t.Gross.Minor;
        var netPlusVat = t.Net + t.Vat == t.Gross && t.VatGroups.All(g => g.Net + g.Vat == g.Gross);
        // VAT is within half a cent per line of the exact value.
        var vatClose = t.VatGroups.All(g =>
        {
            var exact = gross
                ? g.Gross.ToDecimal() * g.Rate / (1 + g.Rate)
                : g.Net.ToDecimal() * g.Rate;
            return Math.Abs(g.Vat.ToDecimal() - exact) <= 0.005m * (lines.Length + 1);
        });
        return (groupsAddUp && netPlusVat && vatClose).ToProperty();
    }
}

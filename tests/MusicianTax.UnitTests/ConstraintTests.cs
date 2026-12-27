using System.Text.Json;
using MusicianTax.Constraints;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class ConstraintTests
{
    private static FieldValue<Money> M(long minor) =>
        new FieldValue<Money>.Present(new Money(minor, Currency.Eur), "", []);

    private static CheckStatus Status(DocumentFields f, string check) =>
        Checks.Run(Checks.ValuesOf(f)).Single(c => c.Name == check).Status;

    private static LineItemFields Line(decimal? q, decimal? p, long? total) =>
        new()
        {
            Description = FieldValue<string>.AbsentValue,
            Quantity = q is { } x
                ? new FieldValue<decimal>.Present(x, "", [])
                : FieldValue<decimal>.AbsentValue,
            UnitPrice = p is { } y
                ? new FieldValue<decimal>.Present(y, "", [])
                : FieldValue<decimal>.AbsentValue,
            VatRate = FieldValue<decimal>.AbsentValue,
            LineTotal = total is { } t ? M(t) : FieldValue<Money>.AbsentValue,
        };

    [Fact]
    public void Totals_must_add_up()
    {
        var ok = Fixtures.EmptyFields() with
        {
            NetTotal = M(10000),
            VatTotal = M(1900),
            GrossTotal = M(11900),
        };
        Assert.Equal(CheckStatus.Satisfied, Status(ok, "net_vat_gross"));
        Assert.Equal(CheckStatus.Satisfied, Status(ok, "vat_rate"));
        var bad = ok with { GrossTotal = M(11901) };
        Assert.Equal(CheckStatus.Violated, Status(bad, "net_vat_gross"));
        Assert.Equal(
            CheckStatus.NotCheckable,
            Status(ok with { VatTotal = FieldValue<Money>.AbsentValue }, "net_vat_gross")
        );
    }

    [Fact]
    public void Included_vat_must_fit_a_german_rate()
    {
        var receipt = Fixtures.EmptyFields() with { GrossTotal = M(895), VatTotal = M(59) };
        Assert.Equal(CheckStatus.Satisfied, Status(receipt, "vat_rate")); // 8.95 × 7/107 = 0.585
        Assert.Equal(CheckStatus.Violated, Status(receipt with { VatTotal = M(61) }, "vat_rate"));
    }

    [Fact]
    public void Lines_allow_discounts_but_not_surplus()
    {
        var f = Fixtures.EmptyFields() with
        {
            NetTotal = M(5000),
            LineItems = [Line(2, 15m, 3000), Line(1, 20m, 2000)],
        };
        Assert.Equal(CheckStatus.Satisfied, Status(f, "lines_sum"));
        Assert.Equal(CheckStatus.Satisfied, Status(f, "line_product"));
        // Document discount of 3 %; line discount of 15 %.
        Assert.Equal(CheckStatus.Satisfied, Status(f with { NetTotal = M(4850) }, "lines_sum"));
        Assert.Equal(
            CheckStatus.Satisfied,
            Status(
                f with
                {
                    LineItems = [Line(1, 203.5m, 17298)],
                    NetTotal = M(17298),
                },
                "line_product"
            )
        );
        Assert.Equal(CheckStatus.Violated, Status(f with { NetTotal = M(5100) }, "lines_sum"));
        Assert.Equal(
            CheckStatus.Violated,
            Status(f with { LineItems = [Line(2, 15m, 3100)] }, "line_product")
        );
    }

    [Fact]
    public void Statement_balance_and_dates()
    {
        StatementLineFields S(long a) =>
            new()
            {
                PaymentId = "",
                BookingDate = FieldValue<DateOnly>.AbsentValue,
                Counterparty = FieldValue<string>.AbsentValue,
                Reference = FieldValue<string>.AbsentValue,
                Amount = M(a),
            };
        var f = Fixtures.EmptyFields() with
        {
            OpeningBalance = M(100000),
            ClosingBalance = M(98282),
            StatementLines = [S(-1718)],
            DocumentDate = new FieldValue<DateOnly>.Present(new DateOnly(2026, 3, 1), "", []),
            DueDate = new FieldValue<DateOnly>.Present(new DateOnly(2026, 2, 1), "", []),
        };
        Assert.Equal(CheckStatus.Satisfied, Status(f, "statement_balance"));
        Assert.Equal(CheckStatus.Violated, Status(f, "period_order"));
        var derived = Assert.Single(
            ConstraintChecker.Derive(f with { ClosingBalance = FieldValue<Money>.AbsentValue })
        );
        Assert.Equal("closing_balance", derived.Field);
    }

    private static DocumentExtraction Extraction(
        DocumentFields f,
        params (string Field, long Minor, double Score)[] alternatives
    ) =>
        new()
        {
            ModelVersion = "test",
            SourceSha256 = "",
            Class = "invoice",
            Source = ExtractionSource.Model,
            Fields = f,
            Scores = new Dictionary<string, double> { ["gross_total"] = 0.9 },
            Review = [],
            Alternatives = alternatives
                .GroupBy(a => a.Field)
                .ToDictionary(
                    g => g.Key,
                    g =>
                        (IReadOnlyList<ValueCandidate>)
                            [
                                .. g.Select(a => new ValueCandidate(
                                    JsonSerializer.SerializeToNode(
                                        new Money(a.Minor, Currency.Eur),
                                        Json.Compact
                                    )!,
                                    "",
                                    a.Score,
                                    []
                                )),
                            ]
                ),
        };

    [Fact]
    public void A_unique_consistent_reading_replaces_a_conflicting_one()
    {
        var f = Fixtures.EmptyFields() with
        {
            NetTotal = M(10000),
            VatTotal = M(1900),
            GrossTotal = M(11990),
        };
        var r = ConstraintChecker.Check(
            Extraction(f, ("gross_total", 11990, 0.9), ("gross_total", 11900, 0.4))
        );
        var d = Assert.Single(r.Decisions);
        Assert.Equal("gross_total", d.Field);
        Assert.Equal(
            11900,
            Assert.IsType<FieldValue<Money>.Present>(r.Fields.GrossTotal).Value.Minor
        );
        Assert.Empty(r.Review);
    }

    [Fact]
    public void Without_a_consistent_reading_the_conflict_is_reported_and_nothing_changes()
    {
        var f = Fixtures.EmptyFields() with
        {
            NetTotal = M(10000),
            VatTotal = M(1900),
            GrossTotal = M(11990),
        };
        var r = ConstraintChecker.Check(
            Extraction(f, ("gross_total", 11990, 0.9), ("gross_total", 12345, 0.4))
        );
        Assert.Empty(r.Decisions);
        Assert.Equal(
            11990,
            Assert.IsType<FieldValue<Money>.Present>(r.Fields.GrossTotal).Value.Minor
        );
        Assert.Contains("conflict:net_vat_gross", r.Review);
    }
}

public class VatStatementCheckTests
{
    private static FieldValue<Money> M(long minor) =>
        new FieldValue<Money>.Present(new Money(minor, Currency.Eur), "", []);

    private static CheckStatus Status(DocumentFields f) =>
        Checks.Run(Checks.ValuesOf(f)).Single(c => c.Name == "vat_statement").Status;

    [Theory]
    [InlineData("small_business_no_vat", 1900, CheckStatus.Violated)]
    [InlineData("exempt_teaching", 700, CheckStatus.Violated)]
    [InlineData("reverse_charge", 0, CheckStatus.Satisfied)]
    [InlineData("small_business_no_vat", 0, CheckStatus.Satisfied)]
    [InlineData("standard", 1900, CheckStatus.NotCheckable)]
    public void Vat_next_to_a_no_vat_statement_is_a_conflict(
        string statement,
        long vat,
        CheckStatus expected
    )
    {
        var f = Fixtures.EmptyFields() with
        {
            NetTotal = M(10000),
            VatTotal = M(vat),
            GrossTotal = M(10000 + vat),
            PrintedVatTreatment = new FieldValue<string>.Present(statement, "", []),
        };
        Assert.Equal(expected, Status(f));
    }
}

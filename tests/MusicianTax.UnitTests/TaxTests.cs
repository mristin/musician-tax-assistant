using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.UnitTests;

public class TaxTests
{
    private static readonly TaxMapping Mapping = new()
    {
        Id = "test",
        Version = "0.1.0",
        TaxYear = 2026,
        Status = "unreviewed",
        Note = "",
        Positions =
        [
            new TaxPosition("income.services", "Honorare", "income", ["performance_fee"]),
            new TaxPosition("expense.material", "Noten", "expense", ["sheet_music"]),
        ],
    };

    private static Money Eur(long m) => new(m, Currency.Eur);

    [Fact]
    public void Drafts_count_each_transaction_once_and_explain_exclusions()
    {
        var day = new DateOnly(2026, 3, 1);
        DraftItem[] items =
        [
            new(
                "pdf",
                "expense",
                "sheet_music",
                day,
                null,
                Eur(10000),
                Eur(700),
                Eur(10700),
                true,
                "t1"
            ),
            new(
                "scan",
                "expense",
                "sheet_music",
                day,
                null,
                Eur(10000),
                Eur(700),
                Eur(10700),
                false,
                "t1"
            ),
            new(
                "gig",
                "income",
                "performance_fee",
                new DateOnly(2025, 12, 20),
                day,
                null,
                null,
                Eur(50000),
                true,
                "t2"
            ),
            new(
                "old",
                "income",
                "performance_fee",
                new DateOnly(2025, 12, 20),
                null,
                null,
                null,
                Eur(1000),
                true,
                "t3"
            ),
            new(
                "usd",
                "expense",
                "sheet_music",
                day,
                null,
                null,
                null,
                new Money(500, Currency.Usd),
                true,
                "t4"
            ),
            new("todo", "expense", "sheet_music", day, null, null, null, Eur(100), false, "t5"),
        ];
        var d = TaxDraftBuilder.Build(Mapping, items, includeUnreviewed: false);
        var material = d.Lines.Single(l => l.Key == "expense.material");
        Assert.Equal((10000L, 700L, 10700L), (material.Net, material.Vat, material.Gross));
        Assert.Equal(["pdf"], material.Documents);

        // Paid in the tax year, invoiced in the year before: the payment date counts.
        Assert.Equal(50000, d.Lines.Single(l => l.Key == "income.services").Gross);
        Assert.Contains(new VatLine("input", "7%", 10000, 700), d.Vat);
        Assert.Contains(d.Excluded, e =>
            e.Document == "scan" && e.Reason == "same transaction as pdf"
        );
        Assert.Contains(d.Excluded, e =>
            e.Document == "old" && e.Reason.Contains("2025", StringComparison.Ordinal)
        );
        Assert.Contains(d.Excluded, e =>
            e.Document == "usd" && e.Reason.Contains("USD", StringComparison.Ordinal)
        );
        Assert.Contains(d.Excluded, e => e.Document == "todo" && e.Reason == "not reviewed");
        Assert.Contains(d.Warnings, w =>
            w.StartsWith("mapping_unreviewed", StringComparison.Ordinal)
        );
        Assert.Contains("ENTWURF", TaxDraftBuilder.ToMarkdown(d), StringComparison.Ordinal);
    }

    [Fact]
    public void Of_two_copies_the_readable_one_is_counted()
    {
        // A severely degraded scan sorts first but shows no amount: the original counts (S21).
        var day = new DateOnly(2026, 3, 22);
        DraftItem[] items =
        [
            new("a-scan", "expense", "sheet_music", null, null, null, null, null, true, "t1"),
            new(
                "b-pdf",
                "expense",
                "sheet_music",
                day,
                null,
                Eur(10000),
                Eur(700),
                Eur(10700),
                true,
                "t1"
            ),
        ];
        var d = TaxDraftBuilder.Build(Mapping, items, includeUnreviewed: false);
        Assert.Equal(["b-pdf"], d.Lines.Single(l => l.Key == "expense.material").Documents);
        Assert.Contains(d.Excluded, e =>
            e.Document == "a-scan" && e.Reason == "same transaction as b-pdf"
        );
    }

    [Fact]
    public void Of_two_copies_the_one_whose_amounts_agree_is_counted()
    {
        // corpus-v5 validation (S33): the severely degraded copy sorts first and shows a VAT
        // of 7,846.00 EUR on a gross of 9.33 EUR; its original prints 41.45 + 7.88 = 49.33.
        var day = new DateOnly(2026, 5, 11);
        DraftItem[] items =
        [
            new(
                "a-scan",
                "expense",
                "sheet_music",
                day,
                day,
                null,
                Eur(784600),
                Eur(933),
                true,
                "t1",
                PaymentStatus.Paid
            ),
            new(
                "b-pdf",
                "expense",
                "sheet_music",
                day,
                day,
                Eur(4145),
                Eur(788),
                Eur(4933),
                true,
                "t1",
                PaymentStatus.Paid
            ),
            // Net and VAT that do not add up to the gross lose against amounts that do.
            new(
                "c-scan",
                "expense",
                "sheet_music",
                day,
                day,
                Eur(22499),
                Eur(1755),
                Eur(24074),
                true,
                "t2",
                PaymentStatus.Paid
            ),
            new(
                "d-pdf",
                "expense",
                "sheet_music",
                day,
                day,
                Eur(22499),
                Eur(1575),
                Eur(24074),
                true,
                "t2",
                PaymentStatus.Paid
            ),
        ];
        var d = TaxDraftBuilder.Build(Mapping, items, includeUnreviewed: false);
        var material = d.Lines.Single(l => l.Key == "expense.material");
        Assert.Equal(["b-pdf", "d-pdf"], material.Documents);
        Assert.Equal(788 + 1575, material.Vat);
        Assert.Contains(d.Excluded, e =>
            e.Document == "a-scan" && e.Reason == "same transaction as b-pdf"
        );
        Assert.Contains(d.Excluded, e =>
            e.Document == "c-scan" && e.Reason == "same transaction as d-pdf"
        );
        Assert.DoesNotContain(d.Warnings, w =>
            w.StartsWith("vat_unknown", StringComparison.Ordinal)
        );
    }

    [Theory]
    // VAT far above the gross (net negative).
    [InlineData(null, 784600L, 933L, 933L)]
    // VAT above any rate (38 % of the net).
    [InlineData(6143L, 2357L, 8500L, 8500L)]
    // A net read above the gross (a negative VAT).
    [InlineData(23100L, null, 20790L, 20790L)]
    public void A_vat_no_rate_allows_is_never_counted_silently(
        long? net,
        long? vat,
        long? gross,
        long counted
    )
    {
        var day = new DateOnly(2026, 5, 11);
        DraftItem[] items =
        [
            new(
                "scan",
                "expense",
                "sheet_music",
                day,
                null,
                net is { } n ? Eur(n) : null,
                vat is { } v ? Eur(v) : null,
                gross is { } g ? Eur(g) : null,
                true,
                "t1"
            ),
        ];
        var d = TaxDraftBuilder.Build(Mapping, items, includeUnreviewed: false);
        var material = d.Lines.Single(l => l.Key == "expense.material");
        Assert.Equal((counted, 0L, counted), (material.Net, material.Vat, material.Gross));
        Assert.Contains("vat_unknown:scan", d.Warnings);
        Assert.Contains(new VatLine("input", "unknown", counted, 0), d.Vat);
    }

    [Theory]
    [InlineData(10000, 1900, true)]
    [InlineData(10000, 2700, true)]
    [InlineData(3, 1, true)]
    [InlineData(0, 0, true)]
    [InlineData(10000, 3200, false)]
    [InlineData(-783667, 784600, false)]
    [InlineData(10000, -10, false)]
    public void Plausible_vat_is_at_most_thirty_percent_of_the_net(long net, long vat, bool ok) =>
        Assert.Equal(ok, TaxDraftBuilder.PlausibleVat(net, vat));

    [Fact]
    public void Shipped_mapping_loads_and_stays_unreviewed_until_signed()
    {
        var m = Json.Read<TaxMapping>(RepoPaths.Combine("mappings", "de", "euer-2026.json"));
        Assert.Equal(SchemaVersions.TaxDraft, m.SchemaVersion);
        Assert.True(m.Status == "unreviewed" || m.ReviewedBy is { Length: > 0 });
        var keys = m.Positions.SelectMany(p => p.Purposes.Select(x => (p.Direction, x))).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }
}

public class TaxDraftSignAndCurrencyTests
{
    private static readonly TaxMapping Mapping = new()
    {
        Id = "test",
        Version = "0.1.0",
        TaxYear = 2026,
        Status = "unreviewed",
        Note = "",
        Positions =
        [
            new TaxPosition("income.services", "Honorare", "income", ["performance_fee"]),
            new TaxPosition("expense.software", "Software", "expense", ["software"]),
        ],
    };

    private static readonly DateOnly Day = new(2026, 5, 4);

    private static DraftItem Gig(string id, long net, long vat, bool reverses = false) =>
        new(
            id,
            "income",
            "performance_fee",
            Day,
            null,
            new Money(net, Currency.Eur),
            new Money(vat, Currency.Eur),
            new Money(net + vat, Currency.Eur),
            true,
            id,
            Reverses: reverses
        );

    [Fact]
    public void A_cancellation_is_subtracted_however_it_is_printed()
    {
        // The Storno prints positive amounts; it still cancels the invoice.
        var d = TaxDraftBuilder.Build(
            Mapping,
            [Gig("invoice", 50000, 3500), Gig("storno", 50000, 3500, reverses: true)],
            includeUnreviewed: false
        );
        Assert.Equal(0, d.Lines.Single(l => l.Key == "income.services").Gross);
        Assert.Equal(0, d.Vat.Where(v => v.Side == "output").Sum(v => v.Vat));

        var negative = TaxDraftBuilder.Build(Mapping, [Gig("credit", -20000, -1400)], false);
        Assert.Equal(-21400, negative.Lines.Single(l => l.Key == "income.services").Gross);
    }

    [Fact]
    public void A_supplier_credit_note_reduces_the_expense_and_the_input_vat()
    {
        DraftItem Software(string id, long net, long vat, string subtype) =>
            new(
                id,
                "expense",
                "software",
                Day,
                Day,
                new Money(net, Currency.Eur),
                new Money(vat, Currency.Eur),
                new Money(net + vat, Currency.Eur),
                true,
                id,
                Reverses: Subtypes.Reverses(subtype)
            );

        // Printed with negative or with positive amounts, the credit is subtracted.
        foreach (var sign in new[] { -1, 1 })
        {
            var d = TaxDraftBuilder.Build(
                Mapping,
                [
                    Software("invoice", 10000, 1900, "invoice_incoming"),
                    Software("credit", sign * 2500, sign * 475, Subtypes.CreditNoteIncoming),
                ],
                includeUnreviewed: false
            );
            Assert.Equal(8925, d.Lines.Single(l => l.Key == "expense.software").Gross);
            Assert.Equal(1425, d.Vat.Where(v => v.Side == "input").Sum(v => v.Vat));
        }

        Assert.False(Subtypes.Reverses("credit_note"));
    }

    [Fact]
    public void A_document_without_a_payment_on_covering_statements_is_left_out()
    {
        var unpaid = Gig("open", 10000, 700) with { Payment = PaymentStatus.NotFound };
        var d = TaxDraftBuilder.Build(Mapping, [unpaid], false);
        Assert.Equal(0, d.Lines.Single(l => l.Key == "income.services").Gross);
        Assert.Contains(
            "no payment found",
            Assert.Single(d.Excluded).Reason,
            StringComparison.Ordinal
        );
    }

    private static DraftItem Plugin(Money? paidEur) =>
        new(
            "plugin",
            "expense",
            "software",
            Day,
            Day,
            null,
            null,
            new Money(9900, Currency.Usd),
            true,
            "plugin",
            PaymentStatus.Paid,
            PaidEur: paidEur
        );

    [Fact]
    public void Foreign_currency_uses_the_booked_amount_then_the_reference_rate()
    {
        var rates = new ExchangeRateTable(
            new ExchangeRateSet
            {
                Source = "test rates",
                Days = [new DailyRates(Day, new Dictionary<string, decimal> { ["USD"] = 1.1m })],
            }
        );
        var booked = TaxDraftBuilder.Build(
            Mapping,
            [Plugin(new Money(-9310, Currency.Eur))],
            false,
            rates
        );
        var c = Assert.Single(booked.Contributions);
        Assert.Equal(9310, c.Gross);
        Assert.Contains("booked", c.Conversion, StringComparison.Ordinal);

        var byRate = TaxDraftBuilder.Build(Mapping, [Plugin(null)], false, rates);
        Assert.Equal(9000, Assert.Single(byRate.Contributions).Gross);

        var none = TaxDraftBuilder.Build(Mapping, [Plugin(null)], false);
        Assert.Contains(
            "mtax fx fetch",
            Assert.Single(none.Excluded).Reason,
            StringComparison.Ordinal
        );
    }

    [Fact]
    public void A_found_payment_without_a_read_date_is_not_reported_missing()
    {
        var invoice = Fixtures.EmptyFields() with
        {
            DocumentDate = new FieldValue<DateOnly>.Present(new DateOnly(2026, 12, 7), "", []),
        };
        IReadOnlyList<(DateOnly, DateOnly)> coverage =
        [
            (new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)),
        ];
        Assert.Equal(
            PaymentStatus.NotFound,
            StatementCoverage.Status("invoice", invoice, null, coverage, 2026)
        );
        Assert.Equal(
            PaymentStatus.Unknown,
            StatementCoverage.Status("invoice", invoice, null, coverage, 2026, paymentFound: true)
        );
    }

    [Fact]
    public void Statement_coverage_merges_adjacent_periods()
    {
        static DocumentFields Statement(DateOnly from, DateOnly to) =>
            Fixtures.EmptyFields() with
            {
                ServicePeriodStart = new FieldValue<DateOnly>.Present(from, "", []),
                ServicePeriodEnd = new FieldValue<DateOnly>.Present(to, "", []),
            };
        var coverage = StatementCoverage.Of([
            Statement(new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31)),
            Statement(new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30)),
        ]);
        Assert.Single(coverage);
        Assert.True(
            StatementCoverage.Covers(coverage, new DateOnly(2026, 3, 1), new DateOnly(2026, 12, 31))
        );
    }
}

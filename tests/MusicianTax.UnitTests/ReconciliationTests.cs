using MusicianTax.Reconciliation;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class ReconciliationTests
{
    private static Money Eur(long minor) => new(minor, Currency.Eur);

    private static PairModel Model(
        IReadOnlyList<string> comparisons,
        Dictionary<string, double> weights,
        double threshold
    ) =>
        new()
        {
            Comparisons = comparisons,
            Weights = comparisons.ToDictionary(
                c => c,
                c =>
                    (IReadOnlyDictionary<string, double>)
                        weights
                            .Where(w => w.Key.StartsWith(c + ":", StringComparison.Ordinal))
                            .ToDictionary(w => w.Key[(c.Length + 1)..], w => w.Value)
            ),
            Threshold = threshold,
            Matches = 0,
            NonMatches = 0,
        };

    private static readonly ReconcilerModel Hand = new()
    {
        ModelVersion = "test",
        Dataset = "test",
        Evidence = Model(
            Reconciler.EvidenceComparisons,
            new()
            {
                ["number:equal"] = 5,
                ["number:differ"] = -5,
                ["amount:equal"] = 2,
            },
            4
        ),
        Lines = Model(Reconciler.LineComparisons, new() { ["amount:equal"] = 1 }, 0),
        Payment = Model(
            Reconciler.PaymentComparisons,
            new()
            {
                ["amount:equal"] = 3,
                ["reference:contains"] = 4,
                ["days:later"] = -6,
            },
            2
        ),
    };

    [Fact]
    public void Copies_group_duplicates_merge_and_the_payment_is_assigned_once()
    {
        var date = new DateOnly(2026, 3, 1);
        Evidence[] evidence =
        [
            new("scan", "RE-42", date, Eur(11900), "Notenhaus", null),
            new("pdf", "RE 42", date, Eur(11900), "Notenhaus", null),
            new("other", "RE-43", date, Eur(11900), "Notenhaus", null),
        ];
        StatementEntry[] lines =
        [
            new("s1#0", date.AddDays(10), Eur(-11900), "Notenhaus", "RE-42"),
            new("s2#3", date.AddDays(10), Eur(-11900), "Notenhaus", "RE-42"),
            new("s2#4", date.AddDays(400), Eur(-11900), "Notenhaus", "RE-43"),
        ];
        var r = Reconciler.Run(Hand, evidence, lines);
        Assert.Equal(2, r.EvidenceGroups.Count);
        Assert.Equal(["scan", "pdf"], r.EvidenceGroups[0]);
        Assert.Equal(["s1#0", "s2#3"], r.LineGroups[0]);

        // RE-42 is paid by the duplicated line; RE-43's line lies outside the window.
        var m = Assert.Single(r.Matches);
        Assert.Equal((0, 0), (m.EvidenceGroup, m.LineGroup));
    }

    [Fact]
    public void Fitted_weights_favour_agreeing_levels()
    {
        var m = PairModel.Fit(
            ["amount"],
            [(["equal"], true), (["equal"], true), (["differ"], false), (["equal"], false)],
            0
        );
        Assert.True(m.Weights["amount"]["equal"] > 0);
        Assert.True(m.Weights["amount"]["differ"] < 0);
    }

    [Fact]
    public void A_missing_value_is_neutral_however_often_non_matches_miss_it()
    {
        var m = PairModel.Fit(
            ["name"],
            [(["high"], true), (["na"], false), (["na"], false), (["none"], false)],
            0
        );
        Assert.Equal(0, m.Weights["name"][PairModel.MissingLevel]);
    }
}

public class SumMatchTests
{
    private static Money Eur(long minor) => new(minor, Currency.Eur);

    private static PairModel Model(IReadOnlyList<string> comparisons, double threshold) =>
        new()
        {
            Comparisons = comparisons,
            Weights = comparisons.ToDictionary(
                c => c,
                c =>
                    (IReadOnlyDictionary<string, double>)
                        new Dictionary<string, double> { ["equal"] = 3, ["contains"] = 4 }
            ),
            Threshold = threshold,
            Matches = 0,
            NonMatches = 0,
        };

    private static readonly ReconcilerModel Hand = new()
    {
        ModelVersion = "test",
        Dataset = "test",
        Evidence = Model(Reconciler.EvidenceComparisons, 100),
        Lines = Model(Reconciler.LineComparisons, 100),
        Payment = Model(Reconciler.PaymentComparisons, 2),
    };

    [Fact]
    public void Subsets_must_be_unique()
    {
        Assert.Equal([0, 2], Reconciler.FindSubset([300, 999, 700], 1000));
        Assert.Null(Reconciler.FindSubset([500, 500, 500], 1000)); // three ways: ambiguous
        Assert.Equal([0, 1, 2], Reconciler.FindSubset([100, 200, 300], 600));
    }

    [Fact]
    public void Partial_and_combined_payments_are_matched_by_sums()
    {
        var day = new DateOnly(2026, 4, 1);
        Evidence[] evidence =
        [
            new("big", "RE-2026-0007", day, Eur(100000), "Felix Muster", "Kulturverein"),
            new("a", "RE-2026-0010", day, Eur(30000), "Felix Muster", "Musikschule Nord"),
            new("b", "RE-2026-0011", day, Eur(20000), "Felix Muster", "Musikschule Nord"),
        ];
        StatementEntry[] lines =
        [
            new(
                "s#0",
                day.AddDays(5),
                Eur(60000),
                "Kulturverein",
                "Rechnung RE-2026-0007 Teilzahlung"
            ),
            new("s#1", day.AddDays(40), Eur(40000), "Kulturverein", "Rechnung RE-2026-0007 Rest"),
            new("s#2", day.AddDays(9), Eur(50000), "Musikschule Nord", "Sammelüberweisung"),
        ];
        var r = Reconciler.Run(Hand, evidence, lines);
        var partial = r.Matches.Where(m => m.Kind == MatchKind.Partial).ToList();
        Assert.Equal(2, partial.Count);
        Assert.All(partial, m => Assert.Equal(["big"], r.EvidenceGroups[m.EvidenceGroup]));
        var combined = r.Matches.Where(m => m.Kind == MatchKind.Combined).ToList();
        Assert.Equal(2, combined.Count);
        Assert.All(combined, m => Assert.Equal(["s#2"], r.LineGroups[m.LineGroup]));
    }

    [Fact]
    public void Instalments_are_found_among_many_transfers_to_a_namesake()
    {
        // Three instalments to "Tonladen Baumann e.K." and, closer in time, many transfers
        // to "Florian Baumann" that share one name token (S21): the strong links go first.
        var day = new DateOnly(2026, 6, 14);
        Evidence[] evidence =
        [
            new("inv", "INV-01044", day, Eur(3248696), "Tonladen Baumann e.K.", "Jonas Fischer"),
        ];
        var lines = new List<StatementEntry>
        {
            new("s#0", day.AddDays(10), Eur(-1082898), "Tonladen Baumann e.K.", null),
            new("s#1", day.AddDays(33), Eur(-1082898), "Tonladen Baumann e.K.", null),
            new("s#2", day.AddDays(70), Eur(-1082900), "Tonladen Baumann e.K.", null),
        };
        for (var i = 0; i < 14; i++)
        {
            lines.Add(
                new($"t#{i}", day.AddDays(i * 3 - 20), Eur(-1000 - i), "Florian Baumann", null)
            );
        }

        var r = Reconciler.Run(Hand, evidence, lines);
        var paid = r.Matches.SelectMany(m => r.LineGroups[m.LineGroup]).Order().ToList();
        Assert.Equal(["s#0", "s#1", "s#2"], paid);
        Assert.All(r.Matches, m => Assert.Equal(MatchKind.Partial, m.Kind));
    }

    [Fact]
    public void Evidence_without_a_read_gross_is_matched_by_net_plus_vat()
    {
        var f = Fixtures.EmptyFields() with
        {
            NetTotal = new FieldValue<Money>.Present(Eur(825491), "", []),
            VatTotal = new FieldValue<Money>.Present(Eur(156843), "", []),
        };
        Assert.Equal(Eur(982334), Evidence.Of("e", f).Gross);
        Assert.Null(Evidence.Of("e", Fixtures.EmptyFields()).Gross);
    }

    [Fact]
    public void Payment_facts_date_a_group_by_its_first_transfer()
    {
        var lines = new[]
        {
            new StatementEntry("s#0", new DateOnly(2026, 3, 9), Eur(-5000), "A", null),
            new StatementEntry("s#1", new DateOnly(2026, 3, 2), Eur(-5000), "A", null),
            new StatementEntry("s#2", new DateOnly(2026, 4, 1), Eur(-7000), "B", null),
            new StatementEntry(
                "s#3",
                new DateOnly(2026, 4, 1),
                new Money(-900, Currency.FromCode("USD")),
                "C",
                null
            ),
        };
        var rec = new MusicianTax.Reconciliation.Reconciliation(
            [
                ["e1", "e2"],
                ["e3"],
                ["e4"],
                ["e5"],
                ["e6"],
            ],
            [
                ["s#0"],
                ["s#1"],
                ["s#2"],
                ["s#3"],
            ],
            [
                new PaymentMatch(0, 0, 3, MatchKind.Partial),
                new PaymentMatch(0, 1, 3, MatchKind.Partial),
                // One transfer for two transactions: no EUR amount per transaction.
                new PaymentMatch(1, 2, 2, MatchKind.Combined),
                new PaymentMatch(2, 2, 2, MatchKind.Combined),
                new PaymentMatch(4, 3, 1, MatchKind.OneToOne),
            ]
        );
        var facts = PaymentFacts.Of(rec, lines);
        Assert.Equal(
            new EvidencePayment("g0", new DateOnly(2026, 3, 2), Eur(10000), Matched: true),
            facts["e1"]
        );
        Assert.Equal("g0", facts["e2"].Group);
        Assert.Equal(
            new EvidencePayment("g1", new DateOnly(2026, 4, 1), null, Matched: true),
            facts["e3"]
        );
        Assert.Equal(new EvidencePayment("g3", null, null), facts["e5"]);
        // A transfer in another currency gives a date but no EUR amount.
        Assert.Equal(
            new EvidencePayment("g4", new DateOnly(2026, 4, 1), null, Matched: true),
            facts["e6"]
        );
    }
}

public class UnpricedMatchTests
{
    private static Money Eur(long minor) => new(minor, Currency.Eur);

    private static Money Usd(long minor) => new(minor, Currency.FromCode("USD"));

    private static PairModel Model(IReadOnlyList<string> comparisons, double threshold) =>
        new()
        {
            Comparisons = comparisons,
            Weights = comparisons.ToDictionary(
                c => c,
                c =>
                    (IReadOnlyDictionary<string, double>)
                        new Dictionary<string, double>
                        {
                            ["equal"] = 3,
                            ["contains"] = 4,
                            ["high"] = 2,
                            ["before"] = -6,
                        }
            ),
            Threshold = threshold,
            Matches = 0,
            NonMatches = 0,
        };

    // No reference column, as on the compact statement (S22).
    private static readonly ReconcilerModel Hand = new()
    {
        ModelVersion = "test",
        Dataset = "test",
        Evidence = Model(Reconciler.EvidenceComparisons, 100),
        Lines = Model(Reconciler.LineComparisons, -1),
        Payment = Model(Reconciler.PaymentComparisons, 0),
    };

    private static readonly DateOnly Day = new(2026, 10, 1);

    [Fact]
    public void A_foreign_currency_invoice_is_matched_to_its_one_linked_euro_transfer()
    {
        Evidence[] evidence =
        [
            new("usd", "RE-2026-0012", Day, Usd(48600), "NorthWave LLC", "Konstantin Fischer"),
        ];
        StatementEntry[] lines =
        [
            new("s#0", Day.AddDays(12), Eur(-45888), "NorthWave LLC", null),
            new("s#1", Day.AddDays(12), Eur(-45888), "Tonladen Baumann e.K.", null),
        ];
        var r = Reconciler.Run(Hand, evidence, lines);
        var m = Assert.Single(r.Matches);
        Assert.Equal(["s#0"], r.LineGroups[m.LineGroup]);
        Assert.Equal(MatchKind.OneToOne, m.Kind);
        // The draft converts it by the booked euro amount (D27).
        Assert.Equal(Eur(45888), PaymentFacts.Of(r, lines)["usd"].PaidEur);
    }

    [Fact]
    public void Evidence_without_an_amount_takes_only_an_unambiguous_transfer()
    {
        Evidence[] evidence =
        [
            new("noamount", "INV-01088", Day, null, "Sabine Baumann", "Konzertbüro Fischer KG"),
            new("monthly", "R-7", Day, null, "Notenkontor Sommer GbR", null),
        ];
        StatementEntry[] lines =
        [
            new("s#0", Day.AddDays(8), Eur(8000), "Konzertbüro Fischer KG", null),
            // Two transfers to the same shop: either could pay it, so neither is taken.
            new("s#1", Day.AddDays(3), Eur(-1200), "Notenkontor Sommer GbR", null),
            new("s#2", Day.AddDays(20), Eur(-1500), "Notenkontor Sommer GbR", null),
        ];
        var r = Reconciler.Run(Hand, evidence, lines);
        var m = Assert.Single(r.Matches);
        Assert.Equal(["noamount"], r.EvidenceGroups[m.EvidenceGroup]);
        Assert.Equal(["s#0"], r.LineGroups[m.LineGroup]);
    }

    [Fact]
    public void A_transfer_before_the_document_or_claimed_twice_is_not_taken()
    {
        Evidence[] evidence =
        [
            new("early", "INV-01303", Day, null, "Mia Winkler", "Klosterkirche Potsdam gGmbH"),
            new("a", null, Day, null, "Tremolowerkstatt", null),
            new("b", null, Day.AddDays(1), null, "Tremolowerkstatt", null),
        ];
        StatementEntry[] lines =
        [
            // 28 days before the invoice: inside the window, but scored below the threshold.
            new("s#0", Day.AddDays(-28), Eur(72100), "Klosterkirche Potsdam gGmbH", null),
            new("s#1", Day.AddDays(10), Eur(-8097), "Tremolowerkstatt", null),
        ];
        Assert.Empty(Reconciler.Run(Hand, evidence, lines).Matches);
    }

    [Fact]
    public void Lines_of_one_payment_group_even_when_a_copy_lost_the_minus_sign()
    {
        StatementEntry a = new("s1#10", Day, Eur(-400), "Saitenforum Weber e.K.", null);
        StatementEntry b = new("s2#10", Day, Eur(400), "Saitenforum Weber e.K.", null);
        Assert.True(Reconciler.LineCandidates(a, b));
        Assert.Equal("equal", Reconciler.CompareLines(a, b)[0]);
        var r = Reconciler.Run(Hand, [], [a, b]);
        Assert.Equal(["s1#10", "s2#10"], Assert.Single(r.LineGroups));
    }
}

public class SplitColumnTests
{
    private static readonly Evidence Invoice = new(
        "e",
        "R010475",
        new DateOnly(2026, 5, 4),
        new Money(8413, Currency.Eur),
        "Telekommunikation Walter KG",
        "Jonas Fischer"
    );

    private static StatementEntry Line(string? counterparty, string? reference) =>
        new(
            "s#0",
            new DateOnly(2026, 5, 10),
            new Money(-8413, Currency.Eur),
            counterparty,
            reference
        );

    [Fact]
    public void A_number_read_into_the_counterparty_still_links_the_line()
    {
        // An unseen layout stacks name and purpose; the tagger split them elsewhere (S22).
        var c = Reconciler.ComparePayment(
            Invoice,
            Line("Telekommunikation Walter R010475 Telekommunikation", "KG Walter KG")
        );
        Assert.Equal("high", c[2]); // the number is no name word
        Assert.Equal("contains", c[3]);
        Assert.True(
            Reconciler.PaymentCandidates(
                Invoice with
                {
                    Gross = null,
                },
                Line("Walter R010475", null)
            )
        );
    }

    [Theory]
    [InlineData("KG Walter KG", "na")] // only words of the names: a split, not a purpose
    [InlineData("e.K.", "na")]
    [InlineData("Mobilfunk privat", "no")] // a purpose without the number
    [InlineData("Rechnung R010999", "no")]
    [InlineData("Rechnung R010475", "contains")]
    public void A_reference_counts_against_a_pair_only_when_it_could_show_the_number(
        string reference,
        string level
    ) =>
        Assert.Equal(
            level,
            Reconciler.ComparePayment(Invoice, Line("Telekommunikation Walter KG", reference))[3]
        );
}

using MusicianTax.Archive;
using MusicianTax.Classification;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.UnitTests;

/// <summary>Purchases used privately too: found by the goods they name, counted with the business share the user enters (D48).</summary>
public sealed class MixedUseTests
{
    private static Money Eur(long m) => new(m, Currency.Eur);

    [Theory]
    [InlineData("laptop", true)]
    [InlineData("gaming-laptop", true)]
    [InlineData("studiomonitor", true)]
    [InlineData("monitore", true)]
    [InlineData("audio-interface", true)]
    [InlineData("usb-mikrofon", true)]
    [InlineData("festplatte", true)]
    [InlineData("laserdrucker", true)]
    [InlineData("pc", true)]
    [InlineData("handy", true)]
    [InlineData("smartphone", true)]
    // A stage plan's monitor mixes, printer's paper, a print shop and a microphone stand are
    // no mixed-use goods.
    [InlineData("monitorwege", false)]
    [InlineData("druckerpapier", false)]
    [InlineData("druckerei", false)]
    [InlineData("mikrofonstativ", false)]
    [InlineData("kopfhörer", false)]
    [InlineData("pcs", false)]
    [InlineData("digitalpiano", false)]
    public void Goods_used_privately_too_are_named_by_their_words(string folded, bool named) =>
        Assert.Equal(named, MixedUseGoods.Names(folded));

    private static IReadOnlyList<IngestedWord> Words(string text) =>
        [
            .. text.Split(' ')
                .Select(
                    (w, i) =>
                        new IngestedWord
                        {
                            Id = $"p1:w{i}",
                            Page = 1,
                            Text = w,
                            Box = new BBox(0.1, 0.1 + (0.01 * i), 0.2, 0.11 + (0.01 * i)),
                            Source = TextSource.PdfText,
                            Confidence = 1,
                            Line = "p1:l0",
                        }
                ),
        ];

    [Fact]
    public void The_first_word_naming_such_goods_is_found_folded()
    {
        // A receipt in a hotel's layout (the head read it as accommodation, S36).
        Assert.Equal(
            "laptop",
            MixedUseGoods.Find(
                Words("Kassenbon Gast Viertelkontor OHG Beschreibung Laptop, Audio-Interface")
            )
        );
        Assert.Null(MixedUseGoods.Find(Words("Rechnung Konzertgitarre Fichte massiv")));
    }

    [Theory]
    [InlineData("", true, null)]
    [InlineData("  ", true, null)]
    [InlineData("60", true, 60)]
    [InlineData("60 %", true, 60)]
    [InlineData("60\u00a0%", true, 60)]
    [InlineData("0", true, 0)]
    [InlineData("100", true, 100)]
    [InlineData("101", false, null)]
    [InlineData("-5", false, null)]
    [InlineData("62,5", false, null)]
    [InlineData("sechzig", false, null)]
    public void A_business_share_is_a_whole_percentage(string text, bool valid, int? percent) =>
        Assert.Equal(new BusinessShareInput(valid, percent), BusinessShares.Parse(text));

    private static readonly TaxMapping Mapping = new()
    {
        Id = "test",
        Version = "0.1.0",
        TaxYear = 2026,
        Status = "unreviewed",
        Note = "",
        Positions =
        [
            new TaxPosition("expense.office", "Büro", "expense", ["office"]),
            new TaxPosition(
                "expense.instruments_equipment",
                "Instrumente",
                "expense",
                ["instrument", "accessories"]
            ),
            new TaxPosition("income.services", "Gagen", "income", ["performance_fee"]),
        ],
    };

    /// <summary>A laptop: 1,000.00 EUR net and 190.00 EUR VAT.</summary>
    private static DraftItem Laptop(
        int? share,
        string purpose = "office",
        IReadOnlyList<DraftLine>? lines = null,
        string direction = "expense"
    ) =>
        new(
            "laptop",
            direction,
            purpose,
            new DateOnly(2026, 3, 2),
            null,
            Eur(100000),
            Eur(19000),
            Eur(119000),
            true,
            "t1",
            Lines: lines,
            BusinessShare: share
        );

    private static (long Net, long Vat, long Gross) Totals(TaxDraft d, string key)
    {
        var l = d.Lines.Single(x => x.Key == key);
        return (l.Net, l.Vat, l.Gross);
    }

    [Fact]
    public void Only_the_business_share_of_net_and_input_vat_counts()
    {
        var draft = TaxDraftBuilder.Build(Mapping, [Laptop(60)], false);
        Assert.Empty(draft.Excluded);
        Assert.Equal((60000, 11400, 71400), Totals(draft, "expense.office"));
        Assert.Equal(
            [("input", "19%", 60000L, 11400L)],
            draft.Vat.Select(v => (v.Side, v.Rate, v.Net, v.Vat))
        );
        Assert.Contains("business_share:laptop:60", draft.Warnings);

        // No share, or all of it: the whole document, without a note.
        foreach (var share in new int?[] { null, 100 })
        {
            var whole = TaxDraftBuilder.Build(Mapping, [Laptop(share)], false);
            Assert.Equal((100000, 19000, 119000), Totals(whole, "expense.office"));
            Assert.DoesNotContain(whole.Warnings, w =>
                w.StartsWith("business_share", StringComparison.Ordinal)
            );
        }
    }

    [Fact]
    public void Below_ten_percent_no_input_vat_counts_only_the_share_of_the_gross()
    {
        var draft = TaxDraftBuilder.Build(Mapping, [Laptop(5)], false);
        Assert.Equal((5950, 0, 5950), Totals(draft, "expense.office"));
        Assert.Equal(
            [("input", "0%", 5950L, 0L)],
            draft.Vat.Select(v => (v.Side, v.Rate, v.Net, v.Vat))
        );
        Assert.Contains("business_share:laptop:5", draft.Warnings);
        Assert.Equal((10000L, 1900L, false), TaxDraftBuilder.BusinessPart(100000, 19000, 10));
        Assert.Equal((10710L, 0L, true), TaxDraftBuilder.BusinessPart(100000, 19000, 9));
        // Half a cent rounds away from zero, for a cancellation too.
        Assert.Equal((1L, 1L, false), TaxDraftBuilder.BusinessPart(1, 1, 50));
        Assert.Equal((-1L, -1L, false), TaxDraftBuilder.BusinessPart(-1, -1, 50));
    }

    [Fact]
    public void No_business_share_leaves_the_document_out_as_private()
    {
        var draft = TaxDraftBuilder.Build(Mapping, [Laptop(0)], false);
        Assert.Equal("business share 0 % (private)", Assert.Single(draft.Excluded).Reason);
        Assert.All(draft.Lines, l => Assert.Equal(0, l.Gross));
    }

    [Fact]
    public void A_mixed_document_needs_purposes_for_its_lines_as_well()
    {
        // The share alone does not say where the laptop goes in the EÜR.
        var alone = TaxDraftBuilder.Build(Mapping, [Laptop(60, "mixed")], false);
        Assert.StartsWith(
            "mixed or unknown purpose",
            Assert.Single(alone.Excluded).Reason,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain(alone.Warnings, w =>
            w.StartsWith("business_share", StringComparison.Ordinal)
        );

        // With purposes per line the share applies to every part, and the parts add up to
        // the business share of the document.
        var split = TaxDraftBuilder.Build(
            Mapping,
            [
                Laptop(
                    60,
                    "mixed",
                    [
                        new DraftLine("office", Eur(70000), 0.19m),
                        new DraftLine("accessories", Eur(30000), 0.19m),
                    ]
                ),
            ],
            false
        );
        Assert.Empty(split.Excluded);
        Assert.Equal((42000, 7980, 49980), Totals(split, "expense.office"));
        Assert.Equal((18000, 3420, 21420), Totals(split, "expense.instruments_equipment"));

        // Below 10 % the printed rates of the lines do not label the shares.
        var low = TaxDraftBuilder.Build(
            Mapping,
            [Laptop(5, "mixed", [new DraftLine("office", Eur(100000), 0.19m)])],
            false
        );
        Assert.Equal(
            [("input", "0%", 5950L, 0L)],
            low.Vat.Select(v => (v.Side, v.Rate, v.Net, v.Vat))
        );
    }

    [Fact]
    public void A_share_on_income_is_ignored()
    {
        var draft = TaxDraftBuilder.Build(
            Mapping,
            [Laptop(60, "performance_fee", direction: "income")],
            false
        );
        Assert.Equal((100000, 19000, 119000), Totals(draft, "income.services"));
    }
}

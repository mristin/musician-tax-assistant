using System.Text.Json;
using MusicianTax.Archive;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.UnitTests;

/// <summary>Corrections of line items and their use in the tax draft (D43).</summary>
public sealed class LineItemTests
{
    private static Money Eur(long m) => new(m, Currency.Eur);

    private static FieldValue<T> P<T>(T value, string text = "") =>
        new FieldValue<T>.Present(value, text, []);

    private static LineItemFields Line(
        string text,
        decimal qty,
        decimal price,
        decimal rate,
        long total
    ) =>
        new()
        {
            Description = P(text, text),
            Quantity = P(qty),
            UnitPrice = P(price),
            VatRate = P(rate),
            LineTotal = P(Eur(total)),
        };

    /// <summary>An invoice of 60,00 + 40,00 net at 19 %: 100,00 + 19,00 = 119,00.</summary>
    private static DocumentFields Invoice() =>
        Fixtures.EmptyFields() with
        {
            NetTotal = P(Eur(10000)),
            VatTotal = P(Eur(1900)),
            GrossTotal = P(Eur(11900)),
            LineItems =
            [
                Line("Saiten", 2, 30, 0.19m, 6000),
                Line("Kolophonium", 1, 40, 0.19m, 4000),
            ],
        };

    [Fact]
    public void Lines_are_edited_added_and_deleted_and_each_change_is_described()
    {
        var fields = Invoice();
        var result = LineItemCorrections.Apply(
            fields,
            null,
            [
                new LineItemInput
                {
                    Source = 0,
                    Quantity = "3",
                    LineTotal = "90,00",
                    Purpose = "accessories",
                },
                new LineItemInput
                {
                    Description = "Notenpult",
                    Quantity = "1",
                    UnitPrice = "10,00",
                    VatRate = "19",
                    LineTotal = "10,00 €",
                },
            ]
        );

        Assert.Empty(result.Errors);
        var lines = result.Fields.LineItems;
        Assert.Equal(2, lines.Count);
        // An unchanged value keeps what was read; a changed one is the typed text.
        Assert.Equal("Saiten", ((FieldValue<string>.Present)lines[0].Description).Value);
        Assert.Equal(3m, ((FieldValue<decimal>.Present)lines[0].Quantity).Value);
        Assert.Equal(Eur(9000), ((FieldValue<Money>.Present)lines[0].LineTotal).Value);
        Assert.Equal(0.19m, ((FieldValue<decimal>.Present)lines[1].VatRate).Value);
        Assert.Equal(Eur(1000), ((FieldValue<Money>.Present)lines[1].LineTotal).Value);
        Assert.Equal(["accessories", null], result.Purposes);
        var ops = result.Changes.Select(c => (string)JsonNode(c)["op"]!).ToList();
        Assert.Equal(["edit", "add", "delete"], ops);
        Assert.Equal(
            "Kolophonium",
            (string)JsonNode(result.Changes[2])["before"]!["description"]!["value"]!
        );
        // The stored fields themselves are not changed.
        Assert.Equal(2, fields.LineItems.Count);
        Assert.Equal(6000, ((FieldValue<Money>.Present)fields.LineItems[0].LineTotal).Value.Minor);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void Lines_that_cannot_be_saved_are_reported()
    {
        var result = LineItemCorrections.Apply(
            Invoice(),
            null,
            [
                new LineItemInput { Source = 0, LineTotal = "zwölf" },
                new LineItemInput { Source = 0 },
                new LineItemInput { Source = 1, VatRate = "16 %" },
                new LineItemInput { Description = "ohne Betrag", Purpose = "mixed" },
            ]
        );

        Assert.Equal(
            [
                (1, "line_total", "invalid"),
                (2, "", "source"),
                (3, "vat_rate", "rate"),
                (4, "purpose", "purpose"),
                (4, "line_total", "no_total"),
            ],
            result.Errors.Select(e => (e.Line, e.Column, e.Code))
        );
        Assert.All(result.Errors, e =>
            Assert.StartsWith("line ", e.Message, StringComparison.Ordinal)
        );
    }

    [Fact]
    public void An_empty_text_clears_a_value_and_another_currency_allows_any_rate()
    {
        var chf = Invoice() with
        {
            NetTotal = P(new Money(10000, Currency.Chf)),
            VatTotal = new FieldValue<Money>.Absent(),
            GrossTotal = new FieldValue<Money>.Absent(),
            LineItems = [],
        };
        var result = LineItemCorrections.Apply(
            chf,
            null,
            [
                new LineItemInput
                {
                    LineTotal = "100,00",
                    VatRate = "8,1 %",
                    Quantity = "",
                },
            ]
        );

        Assert.Empty(result.Errors);
        var line = result.Fields.LineItems[0];
        Assert.IsType<FieldValue<decimal>.Absent>(line.Quantity);
        Assert.Equal(0.081m, ((FieldValue<decimal>.Present)line.VatRate).Value);
        Assert.Equal("CHF", ((FieldValue<Money>.Present)line.LineTotal).Value.Currency.Code);
    }

    [Fact]
    public void Doubts_about_lines_are_warnings()
    {
        // Quantity × unit price differs, and the lines no longer add up to a total.
        var result = LineItemCorrections.Apply(
            Invoice(),
            null,
            [new LineItemInput { Source = 0, Quantity = "5" }, new LineItemInput { Source = 1 }]
        );
        Assert.Empty(result.Errors);
        var product = Assert.Single(result.Warnings);
        Assert.Equal(("line_product", 1), (product.Code, product.Line!.Value));
        Assert.Equal(Eur(15000), product.Expected);
        Assert.Equal(Eur(6000), product.Value);

        var sum = LineItemCorrections.Check(
            Invoice() with
            {
                LineItems = [Line("Saiten", 1, 50, 0.19m, 5000)],
            }
        );
        var w = Assert.Single(sum);
        Assert.Equal("lines_sum", w.Code);
        Assert.Equal(
            (Eur(5000), Eur(10000), Eur(11900)),
            (w.Value!.Value, w.Expected!.Value, w.Other!.Value)
        );

        // The lines add up to the net total, but at 7 % they carry less VAT than printed.
        var vat = LineItemCorrections.Check(
            Invoice() with
            {
                LineItems = [Line("Noten", 1, 100, 0.07m, 10000)],
            }
        );
        var v = Assert.Single(vat);
        Assert.Equal(
            ("lines_vat", Eur(700), Eur(1900)),
            (v.Code, v.Value!.Value, v.Expected!.Value)
        );

        // Gross lines (a receipt) whose included VAT matches: no doubt.
        var receipt = Invoice() with
        {
            LineItems =
            [
                Line("Saiten", 1, 71.40m, 0.19m, 7140),
                Line("Pult", 1, 47.60m, 0.19m, 4760),
            ],
        };
        Assert.Empty(LineItemCorrections.Check(receipt));
        Assert.Equal(
            "line_no_total",
            Assert
                .Single(
                    LineItemCorrections.Check(
                        receipt with
                        {
                            LineItems =
                            [
                                receipt.LineItems[0] with
                                {
                                    LineTotal = new FieldValue<Money>.Absent(),
                                },
                            ],
                        }
                    )
                )
                .Code
        );
    }

    private static readonly TaxMapping Mapping = new()
    {
        Id = "test",
        Version = "0.1.0",
        TaxYear = 2026,
        Status = "unreviewed",
        Note = "",
        Positions =
        [
            new TaxPosition("expense.material", "Noten", "expense", ["sheet_music"]),
            new TaxPosition(
                "expense.instruments_equipment",
                "Instrumente",
                "expense",
                ["instrument", "accessories"]
            ),
        ],
    };

    private static DraftItem Mixed(IReadOnlyList<DraftLine>? lines) =>
        new(
            "shop",
            "expense",
            "mixed",
            new DateOnly(2026, 5, 4),
            null,
            Eur(16000),
            Eur(2440),
            Eur(18440),
            true,
            "t1",
            Lines: lines
        );

    [Fact]
    public void The_draft_splits_a_mixed_document_by_its_corrected_lines()
    {
        // Without lines a mixed purpose is left out for a split by hand.
        var whole = TaxDraftBuilder.Build(Mapping, [Mixed(null)], false);
        Assert.StartsWith(
            "mixed or unknown purpose",
            Assert.Single(whole.Excluded).Reason,
            StringComparison.Ordinal
        );

        // Net lines: 50,00 sheet music at 7 %, 100,00 an instrument at 19 %, 10,00 private.
        var draft = TaxDraftBuilder.Build(
            Mapping,
            [
                Mixed([
                    new DraftLine("sheet_music", Eur(5000), 0.07m),
                    new DraftLine("instrument", Eur(10000), 0.19m),
                    new DraftLine("private", Eur(1000), 0.19m),
                ]),
            ],
            false
        );

        Assert.Empty(draft.Excluded);
        var material = draft.Lines.Single(l => l.Key == "expense.material");
        var instruments = draft.Lines.Single(l => l.Key == "expense.instruments_equipment");
        Assert.Equal((5000, 350, 5350), (material.Net, material.Vat, material.Gross));
        Assert.Equal((10000, 1900, 11900), (instruments.Net, instruments.Vat, instruments.Gross));
        Assert.Equal(["shop"], material.Documents);
        Assert.Equal(
            [("input", "19%", 10000L, 1900L), ("input", "7%", 5000L, 350L)],
            draft.Vat.Select(v => (v.Side, v.Rate, v.Net, v.Vat))
        );
        Assert.Contains("line_no_position:shop:private", draft.Warnings);
        Assert.Equal(2, draft.Contributions.Count);

        // A line without a purpose of its own takes the document's, here mixed.
        var unsplit = TaxDraftBuilder.Build(
            Mapping,
            [Mixed([new DraftLine(null, Eur(16000), 0.19m)])],
            false
        );
        Assert.Single(unsplit.Excluded);
    }

    [Fact]
    public void Split_shares_add_up_to_the_counted_amounts_also_when_the_lines_do_not()
    {
        // Gross lines of 3 × 33,33 (99,99) against a gross total of 100,00 and a net
        // total of 84,03: within the tolerance, gross, every cent allocated.
        var parts = LineSplit.Split(
            [
                new DraftLine("a", Eur(3333), 0.19m),
                new DraftLine("b", Eur(3333), 0.19m),
                new DraftLine("c", Eur(3333), 0.19m),
            ],
            null,
            Eur(8403),
            Eur(10000),
            8403,
            1597,
            out var mismatch
        );
        Assert.False(mismatch);
        Assert.Equal(8403, parts.Sum(p => p.Net));
        Assert.Equal(1597, parts.Sum(p => p.Vat));
        Assert.All(parts, p => Assert.Equal("19%", p.Rate));

        // Lines that add up to neither total still split, in proportion, with a warning.
        var item = Mixed([
            new DraftLine("sheet_music", Eur(1000), null),
            new DraftLine("instrument", Eur(3000), null),
        ]);
        var draft = TaxDraftBuilder.Build(Mapping, [item], false);
        Assert.Contains("lines_mismatch:shop", draft.Warnings);
        Assert.Equal(16000, draft.Lines.Sum(l => l.Net));
        Assert.Equal(2440, draft.Lines.Sum(l => l.Vat));
        Assert.Equal(4000, draft.Lines.Single(l => l.Key == "expense.material").Net);
        Assert.Equal([0L, 0L, 7L], LineSplit.Allocate(7, [0m, 0m, 1m]));
        Assert.Equal([4L, 3L], LineSplit.Allocate(7, [1m, 1m]));
    }

    [Fact]
    public void Only_lines_the_user_corrected_reach_the_draft()
    {
        var row = new DocumentRow
        {
            Sha256 = "x",
            OriginalName = "a.pdf",
            StoredPath = "originals/x.pdf",
            AddedAt = "",
            Class = "receipt",
            Direction = "expense",
            Risk = 0,
            Reviewed = true,
            ClassifierVersion = "",
            ExtractorVersion = "",
            IngestedJson = "{}",
            ClassificationJson = "{}",
            ExtractionJson = "{}",
            ConstraintsJson = "{}",
            FieldsJson = JsonSerializer.Serialize(Invoice(), Json.Compact),
            Fingerprint = "",
        };
        Assert.Null(LineItemCorrections.DraftLines(row));
        var lines = LineItemCorrections.DraftLines(
            row with
            {
                LinePurposesJson = "[\"accessories\",null]",
            }
        )!;
        Assert.Equal(
            [("accessories", 6000L, (decimal?)0.19m), (null, 4000L, 0.19m)],
            lines.Select(l => (l.Purpose, l.Total.Minor, l.VatRate))
        );
    }

    private static System.Text.Json.Nodes.JsonNode JsonNode(string json) =>
        System.Text.Json.Nodes.JsonNode.Parse(json)!;
}

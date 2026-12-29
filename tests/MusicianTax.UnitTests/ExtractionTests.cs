using MusicianTax.Evaluation;
using MusicianTax.Extraction;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class ExtractionTests
{
    /// <summary>A one-page document; each word is (text, x0, y0, width).</summary>
    internal static IngestedDocument Doc(
        params (string Text, double X, double Y, double W)[] words
    ) =>
        new()
        {
            PipelineVersion = "test",
            SourceSha256 = new string('0', 64),
            SourceKind = SourceKind.Pdf,
            FileSize = 1,
            Pages =
            [
                new IngestedPage
                {
                    Index = 1,
                    WidthPt = 595,
                    HeightPt = 842,
                    Rotation = 0,
                    Source = TextSource.PdfText,
                    HasImages = false,
                },
            ],
            Words =
            [
                .. words.Select(
                    (w, i) =>
                        new IngestedWord
                        {
                            Id = $"p1:w{i}",
                            Page = 1,
                            Text = w.Text,
                            Box = new BBox(w.X, w.Y, w.X + w.W, w.Y + 0.012),
                            Source = TextSource.PdfText,
                            Confidence = 1,
                            // Separate ingestion lines on purpose: rows come from geometry.
                            Line = $"p1:l{i}",
                        }
                ),
            ],
            Lines = [],
            Blocks = [],
            Discrepancies = [],
            Problems = [],
        };

    [Theory]
    [InlineData("1.234,56 €", 123456, "EUR")]
    [InlineData("1,234.56", 123456, "EUR")]
    [InlineData("1 234,56", 123456, "EUR")]
    [InlineData("-17,18", -1718, "EUR")]
    [InlineData("17,18-", -1718, "EUR")]
    [InlineData("(17.18)", -1718, "EUR")]
    [InlineData("EUR 5,00", 500, "EUR")]
    [InlineData("£ 12.50", 1250, "GBP")]
    [InlineData("¥ 1,200", 1200, "JPY")]
    [InlineData("11,50", 1150, "EUR")]
    [InlineData("44.95", 4495, "EUR")]
    [InlineData("1.234", 123400, "EUR")]
    public void Amounts_parse(string text, long minor, string currency)
    {
        var m = ValueParsers.Amount(text, Currency.Eur);
        Assert.NotNull(m);
        Assert.Equal(minor, m.Value.Minor);
        Assert.Equal(currency, m.Value.Currency.Code);
    }

    [Theory]
    [InlineData("Rechnung")]
    [InlineData("12,345,6")]
    [InlineData("1,2345")]
    [InlineData("0,001 €")]
    [InlineData("26/781")]
    public void Non_amounts_do_not_parse(string text) =>
        Assert.Null(ValueParsers.Amount(text, Currency.Eur));

    [Theory]
    [InlineData("23.09.2026", "2026-09-23")]
    [InlineData("23.09.26", "2026-09-23")]
    [InlineData("27. Mai 2026", "2026-05-27")]
    [InlineData("2026-09-23", "2026-09-23")]
    [InlineData("Mar 5, 2026", "2026-03-05")]
    [InlineData("March 5, 2026", "2026-03-05")]
    [InlineData("15/09/2026", "2026-09-15")]
    [InlineData("09/15/2026", "2026-09-15")]
    public void Dates_parse(string text, string iso)
    {
        var d = Assert.Single(ValueParsers.Dates(text));
        Assert.Equal(DateOnly.Parse(iso, System.Globalization.CultureInfo.InvariantCulture), d);
    }

    [Fact]
    public void Swappable_slash_dates_give_two_readings()
    {
        var d = ValueParsers.Dates("03/04/2026");
        Assert.Equal([new DateOnly(2026, 4, 3), new DateOnly(2026, 3, 4)], d);
        Assert.Empty(ValueParsers.Dates("31.02.2026"));
    }

    [Fact]
    public void Identifiers_need_valid_checksums()
    {
        Assert.Equal("DE08900400409724100841", ValueParsers.IbanOf("DE08 9004 0040 9724 1008 41"));
        Assert.Null(ValueParsers.IbanOf("DE09 9004 0040 9724 1008 41"));
        Assert.Equal("DE923920017", ValueParsers.VatIdOf("DE923920017"));
        Assert.Null(ValueParsers.VatIdOf("DE923920018"));
        Assert.Equal("44/358/70337", ValueParsers.TaxNumberOf("44/358/70337"));
        Assert.Equal(0.19m, ValueParsers.Rate("19 %"));
        Assert.Equal(0.07m, ValueParsers.Rate("7,0%"));
        Assert.Equal(2.5m, ValueParsers.Number("2,5 Std."));
        Assert.Null(ValueParsers.Number("2 Konzerte"));
    }

    [Theory]
    [InlineData("line_items[3].line_total", "line_items[].line_total")]
    [InlineData("gross_total", "gross_total")]
    [InlineData("gross_total#struck", "O")]
    [InlineData("carry_over", "O")]
    public void Field_paths_map_to_tags(string path, string tag) =>
        Assert.Equal(tag, ExtractionLabels.TagOf(path));

    [Fact]
    public void Rows_are_rebuilt_across_blocks()
    {
        // A label column and a value column at the same height are one row.
        var doc = Doc(
            ("Datum", 0.1, 0.2, 0.08),
            ("01.09.2026", 0.5, 0.2005, 0.1),
            ("Summe", 0.1, 0.3, 0.08)
        );
        var g = GraphBuilder.Build(doc, null, "invoice");
        Assert.Equal(2, g.Lines.Count);
        Assert.Equal([0, 1], g.Lines[0]);
        Assert.Equal(g.Count * GraphBuilder.NodeNames.Count, g.Dense.Length);
        var leftDate = GraphBuilder.NodeNames.ToList().IndexOf("left_kw:date");
        Assert.Equal(1f, g.Dense[1 * GraphBuilder.NodeNames.Count + leftDate]);
        // Edges are symmetric.
        var edges = g.EdgeFrom.Zip(g.EdgeTo).ToHashSet();
        Assert.All(edges, e => Assert.Contains((e.Second, e.First), edges));
    }

    [Fact]
    public void Synthetic_marker_is_not_a_node_but_fiktiv_is()
    {
        var doc = Doc(
            ("MUSTER", 0.1, 0.05, 0.1),
            ("·", 0.21, 0.05, 0.01),
            ("SYNTHETISCH", 0.23, 0.05, 0.15),
            ("Finanzamt", 0.1, 0.1, 0.1),
            ("(fiktiv)", 0.21, 0.1, 0.08)
        );
        var g = GraphBuilder.Build(doc, null, "administrative");
        Assert.Equal(["Finanzamt", "(fiktiv)"], g.Words.Select(w => w.Text));
    }

    private static float[] Probabilities(WordGraph g, params (int Node, string Tag, float P)[] tags)
    {
        var t = Tags.All.Count;
        var p = new float[g.Count * t];
        for (var i = 0; i < g.Count; i++)
        {
            p[i * t] = 1;
        }

        foreach (var (node, tag, prob) in tags)
        {
            p[node * t] = 1 - prob;
            p[node * t + Tags.Index(tag)] = prob;
        }

        return p;
    }

    [Fact]
    public void Decoder_joins_words_and_sets_states()
    {
        var doc = Doc(
            ("Viertel", 0.1, 0.1, 0.08),
            ("GmbH", 0.185, 0.1, 0.05),
            ("Summe", 0.1, 0.5, 0.08),
            ("549,78", 0.5, 0.5, 0.08),
            ("Datum", 0.1, 0.2, 0.08),
            ("x7.1z.2026", 0.5, 0.2, 0.1)
        );
        var g = GraphBuilder.Build(doc, null, "invoice");
        var node = g.Words.Select((w, i) => (w.Text, i)).ToDictionary(x => x.Text, x => x.i);
        var p = Probabilities(
            g,
            (node["Viertel"], "issuer_name", 0.9f),
            (node["GmbH"], "issuer_name", 0.9f),
            (node["549,78"], "gross_total", 0.95f),
            (node["x7.1z.2026"], "document_date", 0.7f)
        );
        var d = Decoder.Decode(g, p, null, doc.Words, null);
        var issuer = Assert.IsType<FieldValue<string>.Present>(d.Fields.IssuerName);
        Assert.Equal("Viertel GmbH", issuer.Value);
        Assert.Equal(
            54978,
            Assert.IsType<FieldValue<Money>.Present>(d.Fields.GrossTotal).Value.Minor
        );
        Assert.IsType<FieldValue<DateOnly>.Illegible>(d.Fields.DocumentDate);
        Assert.IsType<FieldValue<Money>.Absent>(d.Fields.NetTotal);
        Assert.Contains("illegible:document_date", d.Review);
    }

    [Fact]
    public void Decoder_reports_rival_values_as_ambiguous_and_respects_applicability()
    {
        var doc = Doc(
            ("10,00", 0.5, 0.5, 0.08),
            ("12,00", 0.5, 0.7, 0.08),
            ("DE08", 0.1, 0.9, 0.05)
        );
        var g = GraphBuilder.Build(doc, null, "invoice");
        var p = Probabilities(
            g,
            (0, "gross_total", 0.9f),
            (1, "gross_total", 0.85f),
            (2, "account_iban", 0.9f)
        );
        var d = Decoder.Decode(
            g,
            p,
            null,
            doc.Words,
            new HashSet<string>(StringComparer.Ordinal) { "gross_total" }
        );
        var amb = Assert.IsType<FieldValue<Money>.Ambiguous>(d.Fields.GrossTotal);
        Assert.Equal(2, amb.Candidates.Count);
        Assert.IsType<FieldValue<string>.NotApplicable>(d.Fields.AccountIban);
        Assert.Contains("not_applicable_value_found:account_iban", d.Review);
        Assert.Empty(d.Fields.LineItems);
    }

    [Fact]
    public void Decoder_builds_table_rows_from_anchors()
    {
        var doc = Doc(
            ("Saiten", 0.1, 0.30, 0.08),
            ("2", 0.4, 0.30, 0.02),
            ("11,50", 0.7, 0.30, 0.06),
            ("Kolophonium", 0.1, 0.34, 0.1),
            ("extra", 0.1, 0.36, 0.05),
            ("4,20", 0.7, 0.34, 0.06)
        );
        var g = GraphBuilder.Build(doc, null, "receipt");
        var n = g.Words.Select((w, i) => (w.Text, i)).ToDictionary(x => x.Text, x => x.i);
        var p = Probabilities(
            g,
            (n["Saiten"], "line_items[].description", 0.9f),
            (n["2"], "line_items[].quantity", 0.9f),
            (n["11,50"], "line_items[].line_total", 0.9f),
            (n["Kolophonium"], "line_items[].description", 0.9f),
            (n["extra"], "line_items[].description", 0.9f),
            (n["4,20"], "line_items[].line_total", 0.9f)
        );
        var rows = Decoder.Decode(g, p, null, doc.Words, null).Fields.LineItems;
        Assert.Equal(2, rows.Count);
        Assert.Equal(
            "Saiten",
            Assert.IsType<FieldValue<string>.Present>(rows[0].Description).Value
        );
        Assert.Equal(2m, Assert.IsType<FieldValue<decimal>.Present>(rows[0].Quantity).Value);
        Assert.Equal(
            "Kolophonium extra",
            Assert.IsType<FieldValue<string>.Present>(rows[1].Description).Value
        );
        Assert.Equal(420, Assert.IsType<FieldValue<Money>.Present>(rows[1].LineTotal).Value.Minor);
        Assert.IsType<FieldValue<decimal>.Absent>(rows[1].Quantity);
    }

    [Fact]
    public void A_date_wrapped_in_its_cell_is_read_across_its_lines()
    {
        // "15." / "November" / "2026" stacked in a narrow date column (S21).
        var doc = Doc(
            ("15.", 0.08, 0.330, 0.02),
            ("Taktzentrum", 0.19, 0.330, 0.1),
            ("-12,97", 0.87, 0.330, 0.05),
            ("November", 0.08, 0.343, 0.06),
            ("2026", 0.08, 0.356, 0.03)
        );
        var g = GraphBuilder.Build(doc, null, "bank_statement");
        var n = g.Words.Select((w, i) => (w.Text, i)).ToDictionary(x => x.Text, x => x.i);
        var p = Probabilities(
            g,
            (n["15."], "statement_lines[].booking_date", 0.9f),
            (n["November"], "statement_lines[].booking_date", 0.9f),
            (n["2026"], "statement_lines[].booking_date", 0.9f),
            (n["Taktzentrum"], "statement_lines[].counterparty", 0.9f),
            (n["-12,97"], "statement_lines[].amount", 0.9f)
        );
        var line = Assert.Single(Decoder.Decode(g, p, null, doc.Words, null).Fields.StatementLines);
        var date = Assert.IsType<FieldValue<DateOnly>.Present>(line.BookingDate);
        Assert.Equal(new DateOnly(2026, 11, 15), date.Value);
        Assert.Equal("15. November 2026", date.VisibleText);
    }

    [Fact]
    public void Booking_and_value_date_side_by_side_read_as_one_date()
    {
        var parse = Decoder.Repeated(ValueParsers.Dates);
        Assert.Equal([new DateOnly(2026, 1, 3)], parse("03.01.2026 03.01.2026"));
        Assert.Equal(2, parse("03.01.2026 05.01.2026").Count); // two dates: ambiguous
        Assert.Empty(parse("03.01.2026 Miete"));
        Assert.Equal([new DateOnly(2026, 5, 27)], parse("27. Mai 2026"));
    }

    [Fact]
    public void A_speck_after_a_statement_amount_is_dropped()
    {
        var doc = Doc(
            ("12.06.2026", 0.08, 0.330, 0.08),
            ("Saitenforum", 0.19, 0.330, 0.1),
            ("466.48.", 0.87, 0.330, 0.05)
        );
        var g = GraphBuilder.Build(doc, null, "bank_statement");
        var n = g.Words.Select((w, i) => (w.Text, i)).ToDictionary(x => x.Text, x => x.i);
        var p = Probabilities(
            g,
            (n["12.06.2026"], "statement_lines[].booking_date", 0.9f),
            (n["Saitenforum"], "statement_lines[].counterparty", 0.9f),
            (n["466.48."], "statement_lines[].amount", 0.9f)
        );
        var line = Assert.Single(Decoder.Decode(g, p, null, doc.Words, null).Fields.StatementLines);
        Assert.Equal(46648, Assert.IsType<FieldValue<Money>.Present>(line.Amount).Value.Minor);
    }

    [Fact]
    public void A_tagged_running_balance_gives_the_amounts_of_its_lines()
    {
        // An export with a balance column: the tagger took the balance for the amount on
        // every line (S22, leave-family-out check). Opening balance 1.000,00.
        var doc = Doc(
            ("Anfangssaldo", 0.08, 0.200, 0.1),
            ("1.000,00", 0.87, 0.200, 0.06),
            ("02.01.2026", 0.08, 0.300, 0.08),
            ("-160,95", 0.70, 0.300, 0.05),
            ("839,05", 0.87, 0.300, 0.05),
            ("04.01.2026", 0.08, 0.320, 0.08),
            ("-122,90", 0.70, 0.320, 0.05),
            ("716,15", 0.87, 0.320, 0.05),
            ("07.01.2026", 0.08, 0.340, 0.08),
            ("500,00", 0.70, 0.340, 0.05),
            ("1.216,15", 0.87, 0.340, 0.06),
            ("09.01.2026", 0.08, 0.360, 0.08),
            ("-16,15", 0.70, 0.360, 0.05),
            ("1.200,00", 0.87, 0.360, 0.06)
        );
        var g = GraphBuilder.Build(doc, null, "bank_statement");
        var n = g.Words.Select((w, i) => (w.Text, i)).ToDictionary(x => x.Text, x => x.i);
        var p = Probabilities(
            g,
            (n["1.000,00"], "opening_balance", 0.9f),
            (n["02.01.2026"], "statement_lines[].booking_date", 0.9f),
            (n["839,05"], "statement_lines[].amount", 0.9f),
            (n["04.01.2026"], "statement_lines[].booking_date", 0.9f),
            (n["716,15"], "statement_lines[].amount", 0.9f),
            (n["07.01.2026"], "statement_lines[].booking_date", 0.9f),
            (n["1.216,15"], "statement_lines[].amount", 0.9f),
            (n["09.01.2026"], "statement_lines[].booking_date", 0.9f),
            // Both columns tagged on the last line: still one line.
            (n["-16,15"], "statement_lines[].amount", 0.9f),
            (n["1.200,00"], "statement_lines[].amount", 0.9f)
        );
        var d = Decoder.Decode(g, p, null, doc.Words, null);
        Assert.Equal(
            [-16095L, -12290L, 50000L, -1615L],
            d.Fields.StatementLines.Select(l =>
                Assert.IsType<FieldValue<Money>.Present>(l.Amount).Value.Minor
            )
        );
        Assert.Equal(
            "-160,95",
            ((FieldValue<Money>.Present)d.Fields.StatementLines[0].Amount).VisibleText
        );
        Assert.Contains("amount_from_balance:statement_lines", d.Review);
    }

    [Fact]
    public void Amounts_that_are_no_running_balance_are_read_as_tagged()
    {
        var doc = Doc(
            ("02.01.2026", 0.08, 0.300, 0.08),
            ("-160,95", 0.87, 0.300, 0.05),
            ("04.01.2026", 0.08, 0.320, 0.08),
            ("-122,90", 0.87, 0.320, 0.05),
            ("07.01.2026", 0.08, 0.340, 0.08),
            ("500,00", 0.87, 0.340, 0.05)
        );
        var g = GraphBuilder.Build(doc, null, "bank_statement");
        var n = g.Words.Select((w, i) => (w.Text, i)).ToDictionary(x => x.Text, x => x.i);
        var p = Probabilities(
            g,
            [
                .. new[] { "02.01.2026", "04.01.2026", "07.01.2026" }.Select(t =>
                    (n[t], "statement_lines[].booking_date", 0.9f)
                ),
                .. new[] { "-160,95", "-122,90", "500,00" }.Select(t =>
                    (n[t], "statement_lines[].amount", 0.9f)
                ),
            ]
        );
        var d = Decoder.Decode(g, p, null, doc.Words, null);
        Assert.Equal(
            [-16095L, -12290L, 50000L],
            d.Fields.StatementLines.Select(l =>
                Assert.IsType<FieldValue<Money>.Present>(l.Amount).Value.Minor
            )
        );
        Assert.DoesNotContain("amount_from_balance:statement_lines", d.Review);
    }

    [Theory]
    [InlineData("2,10", 0.07)] // 30,00 × 7 % = 2,10: the printed "7 %" is taken
    [InlineData("2,50", null)] // a wrong VAT amount fits no printed rate
    public void An_untagged_breakdown_rate_is_read_from_its_row_when_it_fits(
        string vat,
        double? expected
    )
    {
        var doc = Doc(
            ("7", 0.10, 0.50, 0.02),
            ("%", 0.13, 0.50, 0.02),
            ("30,00", 0.30, 0.50, 0.06),
            (vat, 0.50, 0.50, 0.05),
            ("19", 0.10, 0.60, 0.03),
            ("%", 0.14, 0.60, 0.02)
        );
        var g = GraphBuilder.Build(doc, null, "invoice");
        var n = g.Words.Select((w, i) => (w.Text, i)).ToDictionary(x => x.Text + x.i, x => x.i);
        var p = Probabilities(
            g,
            (n["30,002"], "vat_breakdown[].net", 0.9f),
            (n[vat + "3"], "vat_breakdown[].vat", 0.9f)
        );
        var row = Assert.Single(Decoder.Decode(g, p, null, doc.Words, null).Fields.VatBreakdown);
        if (expected is { } r)
        {
            var rate = Assert.IsType<FieldValue<decimal>.Present>(row.Rate);
            Assert.Equal((decimal)r, rate.Value);
            Assert.Equal("7 %", rate.VisibleText);
        }
        else
        {
            Assert.IsType<FieldValue<decimal>.Absent>(row.Rate);
        }
    }

    [Fact]
    public void Evaluation_scores_values_states_and_rows()
    {
        var truth = Fixtures.EmptyFields() with
        {
            GrossTotal = new FieldValue<Money>.Present(new Money(1150, Currency.Eur), "11,50", []),
            IssuerName = new FieldValue<string>.Present("A  GmbH", "A GmbH", []),
            DueDate = new FieldValue<DateOnly>.Present(new DateOnly(2026, 1, 2), "02.01.2026", []),
            LineItems =
            [
                new LineItemFields
                {
                    Description = new FieldValue<string>.Present("Saiten", "Saiten", []),
                    Quantity = FieldValue<decimal>.AbsentValue,
                    UnitPrice = FieldValue<decimal>.AbsentValue,
                    VatRate = FieldValue<decimal>.AbsentValue,
                    LineTotal = new FieldValue<Money>.Present(
                        new Money(1150, Currency.Eur),
                        "11,50",
                        []
                    ),
                },
            ],
        };
        var predicted = Fixtures.EmptyFields() with
        {
            GrossTotal = new FieldValue<Money>.Present(
                new Money(1150, Currency.Eur),
                "11,50 €",
                []
            ),
            IssuerName = new FieldValue<string>.Present("A GmbH", "A GmbH", []),
            NetTotal = new FieldValue<Money>.Present(new Money(1000, Currency.Eur), "10,00", []),
            LineItems =
            [
                new LineItemFields
                {
                    Description = new FieldValue<string>.Present("Saiten", "Saiten", []),
                    Quantity = new FieldValue<decimal>.Present(1.0m, "1", []),
                    UnitPrice = FieldValue<decimal>.AbsentValue,
                    VatRate = FieldValue<decimal>.AbsentValue,
                    LineTotal = new FieldValue<Money>.Present(
                        new Money(1150, Currency.Eur),
                        "11,50",
                        []
                    ),
                },
            ],
        };
        var o = ExtractionEvaluator.Score("d", truth, predicted);
        var c = o
            .Fields.Select(DocumentOutcome.FieldCounts)
            .Aggregate(Counts.Zero, (a, b) => a + b);
        Assert.Equal(new Counts(2, 1, 1), c); // gross and issuer right; net extra; due date missed
        Assert.Equal(new Counts(1, 0, 0), o.Cells["line_items.description"]);
        Assert.Equal(new Counts(0, 1, 0), o.Cells["line_items.quantity"]);
        Assert.Equal(new Counts(1, 0, 0), o.Rows["line_items"]); // extra cells do not break a row
        Assert.Equal(new Counts(4, 2, 1), o.Total()); // + description and line total; + quantity
    }

    /// <summary>The fields of a document the tagger tags nothing in, decoded as <paramref name="cls"/>.</summary>
    private static DecodedFields Untagged(IngestedDocument doc, string cls)
    {
        var g = GraphBuilder.Build(doc, null, cls);
        return Decoder.Decode(g, Probabilities(g), null, doc.Words, null, cls);
    }

    [Fact]
    public void A_contract_form_gives_the_names_next_to_its_party_labels()
    {
        // contract_form (S23): a label column and a value column; no training layout labels
        // the parties, so the tagger found no issuer in 36 of 36 forms.
        var d = Untagged(
            Doc(
                ("Veranstalter", 0.10, 0.10, 0.10),
                ("Konzertbüro", 0.33, 0.10, 0.09),
                ("Nord", 0.43, 0.10, 0.04),
                ("GmbH", 0.48, 0.10, 0.05),
                ("Künstler/in", 0.10, 0.13, 0.09),
                ("Mia", 0.33, 0.13, 0.03),
                ("Winkler", 0.37, 0.13, 0.06),
                ("4.", 0.08, 0.30, 0.02),
                ("Der", 0.11, 0.30, 0.03),
                ("Veranstalter", 0.15, 0.30, 0.09),
                ("stellt", 0.25, 0.30, 0.05),
                ("Veranstalter", 0.10, 0.50, 0.09),
                ("Künstler", 0.70, 0.50, 0.07)
            ),
            "contract"
        );
        var issuer = Assert.IsType<FieldValue<string>.Present>(d.Fields.IssuerName);
        Assert.Equal("Konzertbüro Nord GmbH", issuer.Value);
        Assert.Equal(Decoder.LabelRowScore, d.Scores["issuer_name"]);
        Assert.Contains("low_score:issuer_name", d.Review);
        Assert.Equal(
            "Mia Winkler",
            Assert.IsType<FieldValue<string>.Present>(d.Fields.RecipientName).Value
        );
    }

    [Fact]
    public void A_party_label_with_a_colon_stops_at_the_address()
    {
        var d = Untagged(
            Doc(
                ("Auftraggeber:", 0.10, 0.10, 0.10),
                ("Musikschule", 0.21, 0.10, 0.09),
                ("Am", 0.31, 0.10, 0.02),
                ("Markt,", 0.34, 0.10, 0.05),
                ("Hauptstraße", 0.40, 0.10, 0.09),
                ("12", 0.50, 0.10, 0.02)
            ),
            "contract"
        );
        Assert.Equal(
            "Musikschule Am Markt",
            Assert.IsType<FieldValue<string>.Present>(d.Fields.IssuerName).Value
        );
    }

    [Fact]
    public void Party_labels_give_nothing_the_tagger_did_not_miss()
    {
        var doc = Doc(
            ("Kulturhaus", 0.10, 0.05, 0.09),
            ("Süd", 0.20, 0.05, 0.04),
            ("Veranstalter", 0.10, 0.10, 0.10),
            ("Konzertbüro", 0.33, 0.10, 0.09),
            ("Nord", 0.43, 0.10, 0.04)
        );
        var g = GraphBuilder.Build(doc, null, "contract");
        var p = Probabilities(g, (0, "issuer_name", 0.9f), (1, "issuer_name", 0.9f));
        var d = Decoder.Decode(g, p, null, doc.Words, null, "contract");
        Assert.Equal(
            "Kulturhaus Süd",
            Assert.IsType<FieldValue<string>.Present>(d.Fields.IssuerName).Value
        );

        // Signature lines, quoted roles and a label outside contracts give nothing.
        var none = Untagged(
            Doc(
                ("Auftraggeber", 0.10, 0.50, 0.10),
                ("Auftragnehmer", 0.70, 0.50, 0.10),
                ("„Veranstalter“", 0.10, 0.60, 0.10),
                ("Konzertbüro", 0.33, 0.60, 0.09)
            ),
            "contract"
        );
        Assert.IsType<FieldValue<string>.Absent>(none.Fields.IssuerName);
        Assert.IsType<FieldValue<string>.Absent>(none.Fields.RecipientName);
        var invoice = Untagged(
            Doc(("Auftraggeber:", 0.10, 0.10, 0.10), ("Konzertbüro", 0.33, 0.10, 0.09)),
            "invoice"
        );
        Assert.IsType<FieldValue<string>.Absent>(invoice.Fields.IssuerName);
    }
}

public class BlockCueTests
{
    [Theory]
    [InlineData("Bachstraße 82", true)]
    [InlineData("Händelplatz 55 · 22765 Hamburg", true)]
    [InlineData("24103 Kiel", true)]
    [InlineData("D-80331 München", true)]
    [InlineData("8001 Zürich", true)]
    [InlineData("12 Baker Street", false)]
    [InlineData("221 Baker St 5", true)]
    [InlineData("Rechnung 2026 vom 04.10.2026", false)]
    [InlineData("Menge 12345 EUR", false)]
    [InlineData("Weg 3", true)]
    public void Address_lines(string line, bool expected) =>
        Assert.Equal(expected, GraphBuilder.IsAddressLine(line.Split(' ')));

    [Theory]
    [InlineData("GmbH", true)]
    [InlineData("e.K.", true)]
    [InlineData("(haftungsbeschränkt)", false)]
    [InlineData("UG", true)]
    [InlineData("Ltd.", true)]
    [InlineData("Musik", false)]
    public void Legal_forms(string word, bool expected) =>
        Assert.Equal(expected, GraphBuilder.IsLegalForm(word));
}

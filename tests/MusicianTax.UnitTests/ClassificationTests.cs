using MusicianTax.Classification;
using MusicianTax.Evaluation;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class ClassificationTests
{
    private static IngestedDocument Doc(params string[] words) =>
        Doc(words.Select((w, i) => (w, 0.1 + (0.01 * i))).ToArray());

    private static IngestedDocument Doc((string Text, double Y)[] words) =>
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
                            Box = new BBox(0.1, w.Y, 0.2, w.Y + 0.01),
                            Source = TextSource.PdfText,
                            Confidence = 1,
                            Line = "p1:l0",
                        }
                ),
            ],
            Lines = [],
            Blocks = [],
            Discrepancies = [],
            Problems = [],
        };

    private static readonly UserProfile Felix = new()
    {
        Names = ["Felix Haas"],
        Ibans = ["DE16900100103764699067"],
        TaxNumbers = ["25/882/10631"],
    };

    private static string[] Tokens(IngestedDocument doc, UserProfile? profile = null) =>
        [.. TextNormalizer.Normalize(doc, profile).Tokens.Select(t => t.Text)];

    [Fact]
    public void Digits_are_masked_and_text_folded() =>
        Assert.Equal(
            ["rechnung", "nr.", "re-0000", "000,00", "€"],
            Tokens(Doc("Rechnung", "Nr.", "RE-2026", "273,70", "€"))
        );

    [Fact]
    public void Synthetic_markers_are_removed()
    {
        Assert.Equal(["summe"], Tokens(Doc("MUSTER", "·", "SYNTHETISCH", "Summe")));
        Assert.Equal(["summe"], Tokens(Doc("Summe", "MUSTER·SYNTHETISCH")));
        Assert.Equal(
            ["dieses", "schreiben", "ist", "ein", "kasse"],
            Tokens(
                Doc(
                    "Dieses",
                    "Schreiben",
                    "ist",
                    "ein",
                    "synthetisches",
                    "Muster",
                    "ohne",
                    "Rechtswirkung.",
                    "Kasse",
                    "(fiktiv)"
                )
            )
        );
    }

    [Fact]
    public void Profile_mentions_become_placeholders()
    {
        var doc = Doc(
            "Felix",
            "Haas",
            "IBAN",
            "DE16",
            "9001",
            "0010",
            "3764",
            "6990",
            "67",
            "St.-Nr.",
            "25/882/10631",
            "Felix"
        );
        Assert.Equal(
            [
                TextNormalizer.SelfName,
                "iban",
                TextNormalizer.SelfIban,
                "st.-nr.",
                TextNormalizer.SelfTaxId,
                "felix",
            ],
            Tokens(doc, Felix)
        );
        Assert.Equal("felix", Tokens(doc)[0]);
    }

    [Fact]
    public void Tfidf_blocks_are_normalized_and_deterministic()
    {
        var texts = new[]
        {
            Doc("Rechnung", "Summe", "Betrag"),
            Doc("Quittung", "Summe", "Bar"),
            Doc("Rechnung", "Summe"),
        }
            .Select(d => TextNormalizer.Normalize(d, null))
            .ToList();
        var vocabulary = Vocabulary.Build(
            texts,
            new TextFeatureSettings { MinDocumentFrequency = 1 }
        );
        Assert.Equal(
            vocabulary.Hash(),
            Vocabulary.Build(texts, new TextFeatureSettings { MinDocumentFrequency = 1 }).Hash()
        );
        Assert.Equal("summe", vocabulary.WordTerms[0]);
        var v = new TextVectorizer(vocabulary).Vectorize(texts[0]);
        Assert.Equal(1.0, v.Dot(v), 5);
        Assert.True(v.Indices.Zip(v.Indices.Skip(1)).All(p => p.First < p.Second));
    }

    [Fact]
    public void Npy_round_trip()
    {
        var bytes = Npy.Write([1.5f, -2f, 3f, 4f, 5f, 6f], 2, 3);
        var (data, shape) = Npy.ReadFloat(bytes);
        Assert.Equal([2, 3], shape);
        Assert.Equal([1.5f, -2f, 3f, 4f, 5f, 6f], data);
        Assert.Equal([7, -1], Npy.ReadInt32(Npy.Write([7, -1])));
        Assert.Equal([1L << 40], Npy.ReadInt64(Npy.Write([1L << 40])));
        Assert.Equal(0, (bytes.Length - 6 * 4) % 64);
    }

    [Theory]
    [InlineData("Gemäß § 19 UStG wird keine Umsatzsteuer berechnet.", "small_business_no_vat")]
    [InlineData(
        "Kein Ausweis der Umsatzsteuer aufgrund der Kleinunternehmerregelung (§ 19 UStG).",
        "small_business_no_vat"
    )]
    [InlineData("Umsatzsteuerfrei nach § 4 Nr. 21 UStG.", "exempt_teaching")]
    [InlineData("VAT exempt under § 4 No. 20 UStG.", "exempt_cultural")]
    [InlineData("Steuerfreie Vermietung gemäß § 4 Nr. 12 a UStG.", "exempt_rent")]
    [InlineData("Umsatzsteuerfrei nach § 4 Nr. 12 a) UStG (Vermietung von Räumen).", "exempt_rent")]
    [InlineData(
        "Steuerschuldnerschaft des Leistungsempfängers (Reverse Charge).",
        "reverse_charge"
    )]
    [InlineData("Der Beitrag enthält Versicherungsteuer; keine Umsatzsteuer.", "insurance_tax")]
    [InlineData("MwSt. 19 % 43,70", "none")]
    [InlineData("§ 4 Nr. 2 der AGB", "none")]
    public void Vat_statements(string text, string expected)
    {
        var doc = Doc(text.Split(' '));
        var result = VatRules.Detect(doc.Words);
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected == "none", result.Evidence.Count == 0);
    }

    [Fact]
    public void Subtype_is_restricted_to_the_class()
    {
        var head = DocumentClassifier.Head(
            ["credit_note", "invoice_incoming", "till_receipt"],
            [0.2, 0.1, 0.9],
            ["credit_note", "invoice_incoming"]
        );
        Assert.Equal("credit_note", head.Value);
        Assert.Equal(0.1, head.Margin, 6);
        Assert.Equal("till_receipt", head.Scores[0].Value);
    }

    [Fact]
    public void Seller_of_an_einvoice_is_compared_with_the_profile()
    {
        static FieldValue<string> P(string v) => new FieldValue<string>.Present(v, v, []);
        var fields = TextNormalizer.WordsOf(Fixtures.EmptyFields());
        Assert.Empty(fields);
        var outgoing = Fixtures.EmptyFields() with { IssuerName = P("Felix Haas") };
        var incoming = Fixtures.EmptyFields() with
        {
            IssuerName = P("Musikhaus Klang GmbH"),
            RecipientName = P("Felix  Haas"),
        };
        Assert.True(DocumentClassifier.SellerIsUser(outgoing, Felix));
        Assert.False(DocumentClassifier.SellerIsUser(incoming, Felix));
        Assert.Null(DocumentClassifier.SellerIsUser(Fixtures.EmptyFields(), Felix));
        Assert.Null(DocumentClassifier.SellerIsUser(outgoing, null));
    }

    [Fact]
    public void Profile_features_locate_the_user()
    {
        var doc = Doc([
            ("Musikhaus", 0.05),
            ("Rechnung", 0.1),
            ("an", 0.2),
            ("Felix", 0.22),
            ("Haas", 0.22),
        ]);
        var text = TextNormalizer.Normalize(doc, Felix);
        var f = DenseFeatures.Compute(doc, text);
        float F(string name) => f[DenseFeatures.Names.ToList().IndexOf(name)];
        Assert.Equal(1, F("has_profile"));
        Assert.Equal(1, F("self_name"));
        Assert.Equal(0.22f, F("self_first_y"), 5);
        Assert.Equal(1, F("self_address_window"));
        Assert.Equal(0, F("self_letterhead"));
        Assert.Equal(0, F("self_iban"));
    }

    [Fact]
    public void Amount_count_matches_the_amount_share()
    {
        var doc = Doc("Gesamt", "12,50", "€", "1.234,00", "3:45", "18.02.2026", "-7,10");
        var text = TextNormalizer.Normalize(doc, null);
        var f = DenseFeatures.Compute(doc, text);
        var share = f[DenseFeatures.Names.ToList().IndexOf("amount_share")];
        // The training script recovers the count from the exported share (D41).
        Assert.Equal(3, DenseFeatures.AmountCount(text));
        Assert.Equal(3, (int)Math.Round(share * text.Words.Count));
        Assert.Equal(
            0,
            DenseFeatures.AmountCount(TextNormalizer.Normalize(Doc("Setlist", "3:45"), null))
        );
    }

    [Fact]
    public void Out_of_scope_metrics_use_the_combined_decision()
    {
        static ClassificationRow Row(string truth, double similarity, bool outOfScope) =>
            new()
            {
                DocumentId = "d",
                World = "w",
                Split = "s",
                Kind = "native",
                Severity = "none",
                Family = "f",
                TruthClass = truth,
                TruthSubtype = "x",
                Class = outOfScope ? DocumentClassifier.Unknown : "invoice",
                ClassClosed = "invoice",
                Subtype = "x",
                Direction = "expense",
                Vat = "none",
                Similarity = similarity,
                OutOfScope = outOfScope,
                MaxClassScore = 0,
                FromEInvoice = false,
                Review = [],
            };
        // A set list: similar enough, but without an amount (D41).
        var rows = new[]
        {
            Row("invoice", 0.5, false),
            Row("invoice", 0.4, false),
            Row(DocumentClassifier.Unknown, 0.45, true),
            Row(DocumentClassifier.Unknown, 0.1, true),
        };
        var m = ClassificationEvaluator.OutOfScope(rows, 0.3, 1);
        Assert.Equal(1.0, m.UnknownRecall);
        Assert.Equal(0.5, m.UnknownRecallSimilarityOnly);
        Assert.Equal(1.0, m.InScopeAccepted);
        Assert.Equal(1, m.MinAmounts);
    }

    [Fact]
    public void Class_thresholds_only_lower_the_threshold()
    {
        var spec = new OutOfScopeSpec
        {
            K = 5,
            InScopeAccept = 0.95,
            Threshold = 0.2967,
            ClassThresholds = new Dictionary<string, double>
            {
                ["bank_statement"] = 0.2807,
                ["invoice"] = 0.35,
            },
            Data = "d",
            Indices = "i",
            Indptr = "p",
            Sha256 = new Dictionary<string, string>(),
        };
        // A compact statement at 0.29 is kept as a bank statement, not as an invoice (D47).
        Assert.Equal(0.2807, spec.ThresholdFor("bank_statement"));
        Assert.Equal(0.2967, spec.ThresholdFor("invoice"));
        Assert.Equal(0.2967, spec.ThresholdFor("receipt"));
        Assert.Equal(
            0.2967,
            (spec with { ClassThresholds = new Dictionary<string, double>() }).ThresholdFor(
                "bank_statement"
            )
        );
    }

    [Fact]
    public void Similarity_only_metrics_use_the_threshold_of_the_row()
    {
        static ClassificationRow Row(string truth, double similarity, double? threshold) =>
            new()
            {
                DocumentId = "d",
                World = "w",
                Split = "s",
                Kind = "native",
                Severity = "none",
                Family = "statement_compact",
                TruthClass = truth,
                TruthSubtype = "x",
                Class = "bank_statement",
                ClassClosed = "bank_statement",
                Subtype = "x",
                Direction = "none",
                Vat = "none",
                Similarity = similarity,
                Threshold = threshold,
                OutOfScope = similarity < (threshold ?? 0.3),
                MaxClassScore = 0,
                FromEInvoice = false,
                Review = [],
            };
        var rows = new[] { Row("bank_statement", 0.29, 0.28), Row("bank_statement", 0.29, null) };
        var m = ClassificationEvaluator.OutOfScope(rows, 0.3, 1);
        Assert.Equal(0.5, m.InScopeAcceptedSimilarityOnly);
        Assert.Equal(0.5, m.InScopeAccepted);
    }

    [Fact]
    public void Macro_f1_and_bootstrap()
    {
        var rows = new List<(string, string, string)>
        {
            ("a", "a", "w1"),
            ("a", "b", "w1"),
            ("b", "b", "w2"),
            ("b", "b", "w3"),
        };
        var m = ClassificationMetrics.Compute(rows, details: true, resamples: 200);
        Assert.Equal(0.75, m.Accuracy);
        // a: P 1, R 0.5, F1 2/3; b: P 2/3, R 1, F1 0.8.
        Assert.Equal((2.0 / 3 + 0.8) / 2, m.MacroF1!.Value, 10);
        Assert.True(m.MacroF1Interval![0] <= m.MacroF1 && m.MacroF1 <= m.MacroF1Interval[1]);
        Assert.Equal(1, m.Confusion!["a"]["b"]);
    }

    [Fact]
    public void Auroc_counts_ties_as_half()
    {
        Assert.Equal(1.0, ClassificationMetrics.Auroc([(0.9, true), (0.1, false)]));
        Assert.Equal(0.5, ClassificationMetrics.Auroc([(0.5, true), (0.5, false)]));
        Assert.Equal(
            0.75,
            ClassificationMetrics.Auroc([(0.9, true), (0.5, true), (0.5, false)])!.Value,
            10
        );
        Assert.Null(ClassificationMetrics.Auroc([(0.9, true)]));
    }

    [Fact]
    public void Nearest_neighbours_average_the_best_k()
    {
        // Three reference rows in a 3-dimensional space: e0, e1, (e0 + e1)/√2.
        var s = (float)(1 / Math.Sqrt(2));
        var nn = new NearestNeighbours([1, 1, s, s], [0, 1, 0, 1], [0, 1, 2, 4], k: 2);
        var q = new SparseVector([0], [1f], 3);
        Assert.Equal((1 + s) / 2, nn.Similarity(q, 3), 5);
    }
}

/// <summary>Shared test data.</summary>
internal static class Fixtures
{
    public static DocumentFields EmptyFields()
    {
        static FieldValue<T> A<T>() => FieldValue<T>.AbsentValue;
        return new DocumentFields
        {
            DocumentNumber = A<string>(),
            DocumentDate = A<DateOnly>(),
            ServicePeriodStart = A<DateOnly>(),
            ServicePeriodEnd = A<DateOnly>(),
            DueDate = A<DateOnly>(),
            IssuerName = A<string>(),
            IssuerVatId = A<string>(),
            IssuerTaxNumber = A<string>(),
            IssuerIban = A<string>(),
            RecipientName = A<string>(),
            Currency = A<string>(),
            NetTotal = A<Money>(),
            VatTotal = A<Money>(),
            GrossTotal = A<Money>(),
            PrintedVatTreatment = A<string>(),
            PaymentReference = A<string>(),
            LineItems = [],
            VatBreakdown = [],
            AccountIban = A<string>(),
            OpeningBalance = A<Money>(),
            ClosingBalance = A<Money>(),
            StatementLines = [],
        };
    }
}

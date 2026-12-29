using MusicianTax.Classification;
using MusicianTax.Features;
using MusicianTax.Ingestion;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.IntegrationTests;

/// <summary>
/// The shipped classifier (models/doc-classifier, DESIGN.md §7.4) on the checked-in fixture,
/// which comes from another seed than the training corpus: native and XML documents, no OCR.
/// The fixture holds every layout family, including those the training corpus held out for
/// its unseen-template test. Since the variety worlds of corpus-v4 (D36) the 90 % bar holds
/// over all families again, as well as on the training families alone.
/// </summary>
public sealed class ClassificationTests
{
    private static readonly string Root = IngestionTests.FindRoot();

    [Fact]
    public void Shipped_model_classifies_the_fixture_and_is_deterministic()
    {
        var fixture = Path.Combine(Root, "tests", "fixtures", "synthetic");
        var data = DatasetLabels.Load(fixture);
        using var model = ClassifierModel.Load(Path.Combine(Root, "models", "doc-classifier"));
        var classifier = new DocumentClassifier(model);
        var corpus = SynthesisConfig.Load(
            Path.Combine(Root, "configs", "synthesis", model.Spec.Dataset + ".json")
        );
        var heldOut = Families.ChooseHeldOut(corpus.FamiliesSeed).ToHashSet(StringComparer.Ordinal);
        int total = 0,
            classCorrect = 0,
            subtypeCorrect = 0,
            seen = 0,
            seenCorrect = 0;
        var wrong = new List<string>();
        foreach (
            var d in data.Documents.Where(d => d.Kind is DocumentKind.Native or DocumentKind.Xml)
        )
        {
            var doc = Ingestor.Ingest(
                File.ReadAllBytes(Path.Combine(fixture, d.File)),
                new IngestionOptions()
            );
            var profile = data.ProfilesByWorld.GetValueOrDefault(d.WorldId);
            var a = classifier.Classify(doc, profile);
            var b = classifier.Classify(doc, profile);
            Assert.Equal(Json.ToBytes(a), Json.ToBytes(b));
            var truth = data.Labels[d.Id];
            if (truth.Class == "unknown")
            {
                continue;
            }

            var predicted = a.FromEInvoice ? "invoice" : a.ClassHead.Value;
            var unseen = heldOut.Contains(d.Family);
            if (predicted != truth.Class || a.Subtype.Value != truth.Subtype)
            {
                wrong.Add(
                    $"{d.Id} ({d.Family}{(unseen ? ", held out" : "")}): "
                        + $"{predicted}/{a.Subtype.Value}, truth {truth.Class}/{truth.Subtype}"
                );
            }

            total++;
            classCorrect += predicted == truth.Class ? 1 : 0;
            if (!unseen)
            {
                seen++;
                seenCorrect += predicted == truth.Class ? 1 : 0;
            }
            subtypeCorrect += a.Subtype.Value == truth.Subtype ? 1 : 0;
        }

        var errors = string.Join("; ", wrong);
        Assert.True(total >= 10, $"only {total} in-scope documents");
        Assert.True(
            seenCorrect >= 0.9 * seen,
            $"class on training families: {seenCorrect} of {seen}; {errors}"
        );
        Assert.True(classCorrect >= 0.9 * total, $"class: {classCorrect} of {total}; {errors}");
        Assert.True(
            subtypeCorrect >= 0.8 * total,
            $"subtype: {subtypeCorrect} of {total}; {errors}"
        );
    }

    /// <summary>
    /// D47: compact bank statements of the S34 proxy corpus (a layout the shipped model never
    /// saw) that the single threshold rejected are kept by the bank statement threshold, and
    /// an out-of-scope inventory with values (corpus-v5 calibration, read as a receipt) stays
    /// rejected under the lower receipt threshold.
    /// </summary>
    [Theory]
    [InlineData("statement_compact-doc_378z9zqvrhq554fcj737", "bank_statement", false)]
    [InlineData("statement_compact-doc_rcmdj487vxd38kkhh1rc", "bank_statement", false)]
    [InlineData("unknown_gear_list-doc_3jh2zkp6wy3g55ebh1we", "receipt", true)]
    public void Class_thresholds_keep_compact_statements_and_reject_unknowns(
        string name,
        string predicted,
        bool outOfScope
    )
    {
        var dir = Path.Combine(Root, "tests", "fixtures", "out-of-scope");
        var doc = Json.Read<IngestedDocument>(Path.Combine(dir, name + ".json"));
        var profile = UserProfile.From(
            Json.Read<Party>(Path.Combine(dir, name + ".musician.json"))
        );
        using var model = ClassifierModel.Load(Path.Combine(Root, "models", "doc-classifier"));
        var result = new DocumentClassifier(model).Classify(doc, profile);
        var o = result.OutOfScope;
        Assert.Equal(predicted, result.ClassHead.Value);
        Assert.Equal(outOfScope, o.IsOutOfScope);
        Assert.Equal(model.Spec.OutOfScope.ThresholdFor(predicted), o.Threshold);
        Assert.True(o.Threshold < model.Spec.OutOfScope.Threshold, $"{o.Threshold}");
        Assert.True(o.Amounts >= o.MinAmounts);
        // Both are below the single threshold: it rejected the statements (S35).
        Assert.True(o.Similarity < model.Spec.OutOfScope.Threshold, $"{o.Similarity}");
    }

    /// <summary>
    /// A receipt for a laptop that an electronics shop printed in a hotel's layout (from a
    /// proxy corpus of S34, not the test split): the purpose head read it as accommodation
    /// from the issuer's name and the layout. Goods used privately too make it mixed, flagged
    /// for the business share (D48).
    /// </summary>
    [Fact]
    public void A_purchase_of_goods_used_privately_too_is_mixed_and_flagged()
    {
        const string text =
            "Kassenbon Gast Viertelkontor OHG Mozartstraße 89a · 14467 Potsdam Datum 07.03.2026 "
            + "Beschreibung USB-Mikrofon Laptop Audio-Interface Bezahlt mit Kreditkarte. "
            + "Vielen Dank für Ihren Aufenthalt! Menge 1 5 1 Einzelpreis 266,50 1.907,50 486,00 "
            + "Betrag 266,50 9.537,50 486,00 USt. Nettobetrag 19 % 8.647,06 SUMME enthaltene MwSt. "
            + "zzgl. USt. Gesamtbetrag 1.642,94 10.290,00 10.290,00 € 1.642,94 € Seite 1 von 1";
        var words = text.Split(' ');
        var doc = new IngestedDocument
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
                            Text = w,
                            Box = new BBox(
                                0.1 + (0.1 * (i % 6)),
                                0.1 + (0.02 * (i / 6)),
                                0.18 + (0.1 * (i % 6)),
                                0.11 + (0.02 * (i / 6))
                            ),
                            Source = TextSource.PdfText,
                            Confidence = 1,
                            Line = $"p1:l{i / 6}",
                        }
                ),
            ],
            Lines = [],
            Blocks = [],
            Discrepancies = [],
            Problems = [],
        };
        using var model = ClassifierModel.Load(Path.Combine(Root, "models", "doc-classifier"));
        var c = new DocumentClassifier(model).Classify(doc, null);
        Assert.Equal("expense", c.Direction.Value);
        Assert.Equal("mixed", c.Purpose!.Value);
        Assert.Contains(MixedUseGoods.ReviewReason, c.Review);
        Assert.Equal(
            "rule:usb-mikrofon",
            Assert.Single(c.Explanations, e => e.Head == "purpose").Top[0].Feature
        );
    }
}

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
}

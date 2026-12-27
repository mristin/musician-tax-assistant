using MusicianTax.Classification;
using MusicianTax.Features;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.IntegrationTests;

/// <summary>
/// The shipped classifier (models/doc-classifier, DESIGN.md §7.4) on the checked-in fixture,
/// which comes from another seed than corpus-v1: native and XML documents, no OCR.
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
        int total = 0,
            classCorrect = 0,
            subtypeCorrect = 0;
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

            total++;
            classCorrect += (a.FromEInvoice ? "invoice" : a.ClassHead.Value) == truth.Class ? 1 : 0;
            subtypeCorrect += a.Subtype.Value == truth.Subtype ? 1 : 0;
        }

        Assert.True(total >= 10, $"only {total} in-scope documents");
        Assert.True(classCorrect >= 0.9 * total, $"class: {classCorrect} of {total}");
        Assert.True(subtypeCorrect >= 0.8 * total, $"subtype: {subtypeCorrect} of {total}");
    }
}

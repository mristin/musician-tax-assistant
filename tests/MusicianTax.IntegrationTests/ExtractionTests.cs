using MusicianTax.Classification;
using MusicianTax.Evaluation;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.IntegrationTests;

/// <summary>
/// The shipped extractor (models/field-extractor, DESIGN.md §7.5) on the checked-in fixture,
/// which comes from another seed than corpus-v1: native documents, no OCR.
/// </summary>
public sealed class ExtractionTests
{
    private static readonly string Root = IngestionTests.FindRoot();

    [Fact]
    public void Shipped_model_extracts_the_fixture_and_is_deterministic()
    {
        var fixture = Path.Combine(Root, "tests", "fixtures", "synthetic");
        var data = DatasetLabels.Load(fixture);
        using var classifierModel = ClassifierModel.Load(
            Path.Combine(Root, "models", "doc-classifier")
        );
        var classifier = new DocumentClassifier(classifierModel);
        using var model = ExtractorModel.Load(Path.Combine(Root, "models", "field-extractor"));
        var extractor = new DocumentExtractor(model);
        var total = Counts.Zero;
        var documents = 0;
        foreach (var d in data.Documents.Where(d => d.Kind == DocumentKind.Native))
        {
            if (data.Labels[d.Id].Class == "unknown")
            {
                continue;
            }

            var doc = Ingestor.Ingest(
                File.ReadAllBytes(Path.Combine(fixture, d.File)),
                new IngestionOptions()
            );
            var profile = data.ProfilesByWorld.GetValueOrDefault(d.WorldId);
            var classified = classifier.Classify(doc, profile);
            var cls = ExtractionExport.ClosedClass(classified);
            var a = extractor.Extract(doc, cls, profile, subtype: classified.Subtype.Value);
            var b = extractor.Extract(doc, cls, profile, subtype: classified.Subtype.Value);
            Assert.Equal(Json.ToBytes(a), Json.ToBytes(b));
            var annotation = Json.Read<DocumentAnnotation>(
                Path.Combine(fixture, "annotations", d.Id + ".json")
            );
            total += ExtractionEvaluator.Score(d.Id, annotation.Fields, a.Fields).Total();
            documents++;
        }

        Assert.True(documents >= 10, $"only {documents} documents");
        Assert.True(total.F1 >= 0.85, $"micro-F1 {total.F1} ({total})");
    }
}

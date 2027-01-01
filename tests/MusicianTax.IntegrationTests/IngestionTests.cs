using MusicianTax.Evaluation;
using MusicianTax.Ingestion;
using MusicianTax.Ingestion.Ocr;
using MusicianTax.Schema;

namespace MusicianTax.IntegrationTests;

/// <summary>
/// Ingestion of the checked-in fixture (DESIGN.md §7.3.8): native and XML documents must be
/// read exactly; OCR of a clean scan must be nearly exact and deterministic.
/// </summary>
public sealed class IngestionTests
{
    private static readonly string Root = FindRoot();

    private static string FixtureDir => Path.Combine(Root, "tests", "fixtures", "synthetic");

    [Fact]
    public void Native_and_xml_documents_of_the_fixture_are_read_exactly()
    {
        var copy = Path.Combine(Path.GetTempPath(), "mtax-ingest-" + Path.GetRandomFileName());
        try
        {
            CopyDirectory(FixtureDir, copy);
            var report = IngestionEvaluator.Run(
                new EvaluationRequest
                {
                    DatasetDir = copy,
                    Engine = "text",
                    Options = new IngestionOptions(),
                    Kinds = [DocumentKind.Native, DocumentKind.Xml],
                }
            );
            var native = report.Strata["kind=native"].Buckets["visible"];
            Assert.True(native.Tokens > 1000);
            Assert.Equal(0, native.CharEdits);
            Assert.Equal(1.0, native.BoxRecall);
            var fields = report.Fields["xml/(all)"];
            Assert.True(fields.Count > 10);
            Assert.Equal(fields.Count, fields.Correct);
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
    }

    [Fact]
    public void Ocr_of_a_clean_scan_is_nearly_exact_and_deterministic()
    {
        const string Doc = "doc_ewepw2tvcsfka9p7drh2";
        var models = Path.Combine(Root, "models", "ppocr-v5-latin");
        using var engine = PaddleOcrEngine.Load(models);
        var options = new IngestionOptions { Ocr = engine };
        var bytes = File.ReadAllBytes(Path.Combine(FixtureDir, "pdf", Doc + ".pdf"));
        var runs = new IngestedDocument[2];
        Parallel.For(0, 2, i => runs[i] = Ingestor.Ingest(bytes, options));

        Assert.Equal(Json.ToBytes(runs[0]), Json.ToBytes(runs[1]));
        var result = runs[0];
        Assert.Equal(TextSource.Ocr, Assert.Single(result.Pages).Source);
        Assert.All(result.Words, w => Assert.InRange(w.Confidence, 0, 1));

        var annotation = Json.Read<DocumentAnnotation>(
            Path.Combine(FixtureDir, "annotations", Doc + ".json")
        );
        var counts = PageMatcher.Score(
            annotation.Tokens,
            [.. result.Words.Select(w => new PredictedWord(w.Text, w.Box, w.Confidence))]
        );
        var visible = counts.Buckets[Bucket.Visible];
        var cer = (double)visible.CharEdits / visible.Chars;
        var recall = (double)visible.BoxHits / visible.Tokens;
        Assert.True(cer < 0.03, $"CER {cer:P2}");
        Assert.True(recall > 0.9, $"box recall {recall:P2}");
    }

    private static void CopyDirectory(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    internal static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MusicianTax.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}

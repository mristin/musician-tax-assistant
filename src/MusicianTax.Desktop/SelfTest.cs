using System.Globalization;
using System.Text;
using MusicianTax.Archive;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Ingestion.Pdf;
using MusicianTax.Schema;
using SkiaSharp;

namespace MusicianTax.Desktop;

/// <summary>
/// Headless self-test of a published build (<c>mtax-desktop --self-test</c>, run by
/// dev/publish.py): finds the bundled models and tax mapping, reads every interface
/// catalogue, loads the models (ONNX Runtime), draws a synthetic PDF (PDFium), reads it with
/// OCR and adds it to a temporary archive (SQLite), and loads the drawing libraries of the
/// window (SkiaSharp, HarfBuzz). Opens no window and prints no private data.
/// </summary>
internal static class SelfTest
{
    private const string SyntheticLine = "Rechnung Nr. 2026-017";

    public static int Run()
    {
        try
        {
            return RunChecks();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Self-test FAILED: {e}");
            return 1;
        }
    }

    private static int RunChecks()
    {
        var languages = UiLanguages.All;
        if (languages.Count < 2 || languages.Count != UiLanguages.Codes().Count)
        {
            return Fail($"expected every catalogue to load, got {languages.Count}.");
        }

        if (languages.Any(l => string.IsNullOrEmpty(l.Texts.ErrorNoModels)))
        {
            return Fail("a catalogue has empty texts.");
        }

        Console.WriteLine(
            $"catalogues: {string.Join(", ", languages.Select(l => l.Code))} ({languages.Count})"
        );

        // Only the application's own folders: a package must not depend on a checkout.
        var options = DesktopOptions.Parse([], ModelPaths.ApplicationSearchDirs());
        if (options.Models is not { } paths)
        {
            return Fail("no models next to the application.");
        }

        Console.WriteLine($"models: {Path.GetFullPath(paths.ModelsDir)}");
        if (options.MappingFile is not { } mappingFile)
        {
            return Fail("no tax mapping next to the models.");
        }

        var mapping = Json.Read<TaxMapping>(mappingFile);
        Console.WriteLine($"mapping: {Path.GetFileName(mappingFile)}");

        using var models = ArchiveModels.Load(paths);
        if (models.Ingestion.Ocr is not { } ocr)
        {
            return Fail("the OCR engine was not loaded.");
        }

        Console.WriteLine(
            $"loaded: classifier {models.Classifier.Spec.ModelVersion}, extractor {models.Extractor.Spec.ModelVersion}, "
                + $"calibration {(models.Calibration is null ? "none" : "yes")}, reconciler {(models.Reconciler is null ? "none" : "yes")}, OCR {ocr.Name}"
        );

        var pdf = SyntheticPdf(SyntheticLine);
        var page = PageRenderer.Render(pdf).Single();
        var words = ocr.Recognize(
            new RenderedPage(page.Width, page.Height, page.Bgra),
            CancellationToken.None
        );
        var text = string.Join(" ", words.Select(w => w.Text));
        if (!text.Contains("Rechnung", StringComparison.OrdinalIgnoreCase))
        {
            return Fail($"OCR did not read the synthetic page (got \"{text}\").");
        }

        Console.WriteLine($"PDFium + OCR: {page.Width}x{page.Height} px, read \"{text}\"");

        var dir = Path.Combine(
            Path.GetTempPath(),
            $"mtax-self-test-{Environment.ProcessId.ToString(CultureInfo.InvariantCulture)}"
        );
        try
        {
            using (var store = ArchiveStore.Open(dir))
            {
                var added = models.Service(store).Add(pdf, "self-test.pdf");
                Console.WriteLine(
                    $"archive: schema {store.SchemaVersion}, added as {added.Document.Class}, {store.Documents().Count} document(s)"
                );
            }
        }
        finally
        {
            TryDelete(dir);
        }

        using (var surface = SKSurface.Create(new SKImageInfo(16, 16)))
        using (var buffer = new HarfBuzzSharp.Buffer())
        {
            buffer.AddUtf8("Steuer");
            Console.WriteLine(
                $"SkiaSharp + HarfBuzz: surface {(surface is null ? "missing" : "ok")}, {buffer.Length} glyph slots"
            );
            if (surface is null)
            {
                return Fail("SkiaSharp could not create a surface.");
            }
        }

        Console.WriteLine(
            $"Self-test OK ({mapping.Positions.Count} tax positions, {languages.Count} languages)."
        );
        return 0;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine($"Self-test FAILED: {message}");
        return 1;
    }

    private static void TryDelete(string dir)
    {
        try
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
        catch (IOException)
        {
            // SQLite may still hold the file on Windows; the folder is in the temp directory.
        }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>One A4 page with one line in Helvetica (drawn by PDFium's built-in fonts).</summary>
    private static byte[] SyntheticPdf(string line)
    {
        var content = $"BT /F1 28 Tf 72 700 Td ({line}) Tj ET";
        string[] objects =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 5 0 R >> >> /Contents 4 0 R >>",
            $"<< /Length {content.Length.ToString(CultureInfo.InvariantCulture)} >>\nstream\n{content}\nendstream",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
        ];
        var pdf = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (var i = 0; i < objects.Length; i++)
        {
            offsets.Add(pdf.Length);
            pdf.Append(CultureInfo.InvariantCulture, $"{i + 1} 0 obj\n{objects[i]}\nendobj\n");
        }

        var xref = pdf.Length;
        pdf.Append(
            CultureInfo.InvariantCulture,
            $"xref\n0 {objects.Length + 1}\n0000000000 65535 f \n"
        );
        foreach (var offset in offsets)
        {
            pdf.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        pdf.Append(
            CultureInfo.InvariantCulture,
            $"trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n"
        );
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }
}

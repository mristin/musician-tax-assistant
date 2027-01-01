using MusicianTax.Rendering;
using MusicianTax.Schema;
using MusicianTax.Synthesis;
using SkiaSharp;

namespace MusicianTax.UnitTests;

public class RenderingTests
{
    private static readonly SynthesisConfig Config = new()
    {
        Name = "test",
        Seed = 42,
        SplitDocumentTargets = new Dictionary<string, int> { [Splits.Train] = 40 },
        SupplierPoolSize = 40,
        EnsureCoverage = true,
    };

    private static IEnumerable<DocumentSpec> Specs(
        int worlds,
        string split = Splits.Train,
        bool variety = false
    )
    {
        var gen = new WorldGenerator(Config, SupplierPool.Build(Config));
        for (var w = 0; w < worlds; w++)
        {
            foreach (
                var d in gen.Generate(variety ? 100 + w : w, split, variety)
                    .Documents.Where(d => FamilyRegistry.Has(d.Family))
            )
            {
                yield return d;
            }
        }
    }

    [Fact]
    public void Text_measurement_matches_skia()
    {
        var fonts = FontRegistry.Default;
        var f = new FontRef("dejavu_sans");
        using var font = fonts.CreateFont(f, 10);
        var expected = font.MeasureText("Rechnungsbetrag 1.234,56 €");
        Assert.Equal(expected, fonts.Measure("Rechnungsbetrag 1.234,56 €", f, 10), 3);
    }

    /// <summary>
    /// The widths from the font tables equal Skia's with FreeType (Linux) exactly, so the
    /// fixture and the corpora do not change. Other font engines round differently.
    /// </summary>
    [Fact]
    public void Text_measurement_is_bit_identical_to_skia_on_linux()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        const string text = "Übungsraum Köln, Nr. 4711: 1.234,56 € (19 % USt.)";
        var fonts = FontRegistry.Default;
        foreach (var family in FontRegistry.FamilyKeys)
        {
            foreach (var style in Enum.GetValues<FontStyle>())
            {
                var f = new FontRef(family, style);
                using var font = fonts.CreateFont(f, 1000);
                Assert.Equal((double)font.MeasureText(text), fonts.Measure(text, f, 1000));
            }
        }
    }

    [Fact]
    public void Native_pdfs_agree_with_their_annotations()
    {
        var renderer = new DocumentRenderer(FontRegistry.Default, Config.Seed);
        var dump = Environment.GetEnvironmentVariable("MTAX_DUMP_DIR");
        var problems = new List<string>();
        var count = 0;
        foreach (
            var spec in Specs(3)
                .Concat(Specs(1, Splits.TestUnseenTemplate))
                .Concat(Specs(1, Splits.TestUnknown))
                .Concat(Specs(3, variety: true))
        )
        {
            var doc = renderer.Render(spec);
            count++;
            problems.AddRange(
                PdfVerifier.Verify(doc.Pdf, doc.Annotation).Select(p => $"[{spec.Family}] {p}")
            );
            foreach (var token in doc.Annotation.Tokens)
            {
                Assert.True(
                    token.Box.IsWithinUnit(),
                    $"{spec.Family} {token.Id} {token.Text} {token.Box}"
                );
            }

            if (dump is not null)
            {
                Directory.CreateDirectory(dump);
                File.WriteAllBytes(Path.Combine(dump, $"{spec.Family}_{spec.Id}.pdf"), doc.Pdf);
                using var bmp = renderer.Skia.RenderRaster(doc.Layout, 1, 100);
                using var data = bmp.Encode(SKEncodedImageFormat.Png, 100);
                File.WriteAllBytes(
                    Path.Combine(dump, $"{spec.Family}_{spec.Id}.png"),
                    data.ToArray()
                );
            }
        }

        Assert.True(count > 20, $"Only {count} documents rendered.");
        Assert.True(problems.Count == 0, string.Join("\n", problems.Take(40)));
    }

    [Fact]
    public void Every_family_is_registered_and_matches_its_class()
    {
        foreach (var name in Families.All)
        {
            Assert.True(FamilyRegistry.Has(name), name);
            Assert.Equal(Families.ClassOf(name), FamilyRegistry.Get(name).Class);
        }
    }

    [Fact]
    public void Rendering_is_deterministic()
    {
        var spec = Specs(1).First();
        var a = new DocumentRenderer(FontRegistry.Default, Config.Seed).Render(spec);
        var b = new DocumentRenderer(FontRegistry.Default, Config.Seed).Render(spec);
        Assert.Equal(Json.ToBytes(a.Annotation), Json.ToBytes(b.Annotation));
        Assert.Equal(a.Pdf, b.Pdf);
    }
}

using System.Xml.Linq;
using MusicianTax.Dataset;
using MusicianTax.Degradation;
using MusicianTax.Rendering;
using MusicianTax.Schema;
using MusicianTax.Synthesis;
using UglyToad.PdfPig;

namespace MusicianTax.UnitTests;

public class DatasetPartsTests
{
    private static readonly SynthesisConfig Config = new()
    {
        Name = "test",
        Seed = 7,
        SplitDocumentTargets = new Dictionary<string, int> { [Splits.Train] = 40 },
        SupplierPoolSize = 40,
        EnsureCoverage = true,
    };

    private static DocumentSpec Invoice() =>
        new WorldGenerator(Config, SupplierPool.Build(Config))
            .Generate(0, Splits.Train)
            .Documents.First(d => d.Class == DocumentClass.Invoice && d.Transaction is not null);

    [Fact]
    public void Cii_xml_is_well_formed_and_carries_the_totals()
    {
        var spec = Invoice();
        var xml = CiiXml.Write(spec);
        var doc = XDocument.Parse(System.Text.Encoding.UTF8.GetString(xml));
        XNamespace ram =
            "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
        Assert.Equal(
            CiiXml.Amount(spec.Transaction!.GrossTotal),
            doc.Descendants(ram + "GrandTotalAmount").Single().Value
        );
        Assert.Equal(
            spec.Transaction.Lines.Count,
            doc.Descendants(ram + "IncludedSupplyChainTradeLineItem").Count()
        );
        Assert.Equal((byte)'\n', xml[^1]);
        Assert.DoesNotContain((byte)'\r', xml);
    }

    [Fact]
    public void Hybrid_pdf_keeps_the_text_and_carries_the_xml()
    {
        var spec = Invoice();
        var rendered = new DocumentRenderer(FontRegistry.Default, Config.Seed).Render(spec);
        var xml = CiiXml.Write(spec);
        var hybrid = HybridPdf.Embed(rendered.Pdf, xml);
        Assert.Equal(rendered.Pdf, hybrid.AsSpan(0, rendered.Pdf.Length).ToArray());
        Assert.Empty(PdfVerifier.Verify(hybrid, rendered.Annotation));
        using var pdf = PdfDocument.Open(hybrid);
        Assert.True(pdf.Advanced.TryGetEmbeddedFiles(out var files));
        var file = Assert.Single(files);
        Assert.Equal(HybridPdf.AttachmentName, file.Name);
        Assert.Equal(xml, file.Bytes.ToArray());
        Assert.Equal(hybrid, HybridPdf.Embed(rendered.Pdf, xml));
    }

    [Fact]
    public void Undegraded_geometry_is_the_identity()
    {
        var p = Degrader.Sample(SeverityTier.None, Rng.For(1, "x"));
        Assert.Equal(Homography.Identity.M, Degrader.Geometry(p, 1.414).M);
        Assert.Empty(p.ToOps());
    }

    [Theory]
    [InlineData(SeverityTier.Light)]
    [InlineData(SeverityTier.Medium)]
    [InlineData(SeverityTier.Severe)]
    public void Degradation_sampling_is_deterministic_and_maps_the_page_near_itself(
        SeverityTier tier
    )
    {
        for (var i = 0; i < 50; i++)
        {
            var a = Degrader.Sample(tier, Rng.For(3, $"d/{i}"));
            var b = Degrader.Sample(tier, Rng.For(3, $"d/{i}"));
            Assert.Equal(
                a.ToOps().Select(o => (o.Name, string.Join(",", o.Parameters))),
                b.ToOps().Select(o => (o.Name, string.Join(",", o.Parameters)))
            );
            var h = Degrader.Geometry(a, 1.414);
            var centre = h.Apply(new Point2(0.5, 0.5));
            Assert.InRange(centre.X, 0.4, 0.6);
            Assert.InRange(centre.Y, 0.4, 0.6);
        }
    }

    [Fact]
    public void Visibility_flags_tokens_outside_the_page_as_clipped()
    {
        var p = Degrader.Sample(SeverityTier.Light, Rng.For(1, "v"));
        var box = new BBox(0.95, 0.5, 1.2, 0.52);
        var quad = Homography.Identity.Apply(box);
        Assert.Equal(Visibility.Clipped, Degrader.TokenVisibility(box, quad, 1754, p));
        var inside = new BBox(0.1, 0.5, 0.3, 0.515);
        Assert.Equal(
            Visibility.Visible,
            Degrader.TokenVisibility(inside, Homography.Identity.Apply(inside), 1754, p)
        );
    }

    [Fact]
    public void Safe_path_refuses_escapes()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtax-root");
        Assert.Throws<InvalidOperationException>(() => SafePath.Under(root, "../outside.json"));
        Assert.StartsWith(
            Path.GetFullPath(root),
            SafePath.Under(root, "pdf/a.pdf"),
            StringComparison.Ordinal
        );
    }
}

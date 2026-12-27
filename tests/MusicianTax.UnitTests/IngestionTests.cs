using System.Text;
using MusicianTax.Ingestion;
using MusicianTax.Ingestion.EInvoices;
using MusicianTax.Ingestion.Layout;
using MusicianTax.Ingestion.Ocr;
using MusicianTax.Ingestion.Pdf;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class IngestionTests
{
    private static string Fixture(params string[] parts) =>
        RepoPaths.Combine(["tests", "fixtures", "synthetic", .. parts]);

    /// <summary>Upright glyphs of one letter each, 10 pt, on a 600 × 800 pt page.</summary>
    private static List<Glyph> Line(string text, double x, double baseline, double advance = 6)
    {
        var glyphs = new List<Glyph>();
        foreach (var ch in text)
        {
            if (ch != ' ')
            {
                glyphs.Add(
                    new Glyph(
                        ch.ToString(),
                        x,
                        baseline,
                        x + advance,
                        baseline,
                        10,
                        PdfCoordinates.FromPdfUserSpace(
                            x,
                            baseline - 2,
                            x + advance,
                            baseline + 8,
                            600,
                            800
                        ),
                        null,
                        null,
                        1,
                        IsWord: false
                    )
                );
            }

            x += advance;
        }

        return glyphs;
    }

    [Fact]
    public void Layout_splits_words_at_gaps_and_reads_columns_left_first()
    {
        // Two columns far apart, two lines each, given in a scrambled order.
        var glyphs = new List<Glyph>();
        glyphs.AddRange(Line("Netto 100,00", 350, 700));
        glyphs.AddRange(Line("Erika Muster", 50, 700));
        glyphs.AddRange(Line("Hauptstr. 1", 50, 686));
        glyphs.AddRange(Line("Brutto 119,00", 350, 686));
        glyphs.Reverse();

        var blocks = TextLayout.Lay(glyphs, 600, 800);
        var lines = blocks
            .SelectMany(b => b.Lines)
            .Select(l => string.Join(" ", l.Words.Select(w => w.Text)))
            .ToList();
        Assert.Equal(["Erika Muster", "Hauptstr. 1", "Netto 100,00", "Brutto 119,00"], lines);
        Assert.Equal(2, blocks.Count);
        Assert.All(blocks.SelectMany(b => b.Lines).SelectMany(l => l.Words), w =>
            Assert.Null(w.Quad)
        );
    }

    [Fact]
    public void Layout_keeps_ocr_words_apart_even_when_close()
    {
        Glyph Word(string text, double x0, double x1) =>
            new(
                text,
                x0,
                700,
                x1,
                700,
                10,
                PdfCoordinates.FromPdfUserSpace(x0, 698, x1, 708, 600, 800),
                null,
                null,
                0.9,
                IsWord: true
            );

        var blocks = TextLayout.Lay([Word("12,50", 100, 130), Word("EUR", 130.5, 150)], 600, 800);
        Assert.Equal(["12,50", "EUR"], blocks.Single().Lines.Single().Words.Select(w => w.Text));
    }

    [Fact]
    public void Sniff_recognizes_pdf_and_xml()
    {
        Assert.Equal(SourceKind.Pdf, Ingestor.Sniff("%PDF-1.7\n"u8));
        Assert.Equal(SourceKind.Xml, Ingestor.Sniff("\uFEFF  <?xml version=\"1.0\"?><a/>"u8));
        Assert.Null(Ingestor.Sniff("PK\u0003\u0004"u8));
    }

    [Fact]
    public void Native_fixture_page_is_read_from_the_text_layer_exactly()
    {
        var pdf = Fixture("pdf", "doc_6d8xtcjje72vqf75gtxx.pdf");
        RepoPaths.AssertNotLfsPointer(pdf);
        var result = Ingestor.Ingest(File.ReadAllBytes(pdf), new IngestionOptions());
        var annotation = Json.Read<DocumentAnnotation>(
            Fixture("annotations", "doc_6d8xtcjje72vqf75gtxx.json")
        );

        Assert.Equal(TextSource.PdfText, Assert.Single(result.Pages).Source);
        Assert.Equal(
            annotation.Tokens.Select(t => t.Text).Order(StringComparer.Ordinal),
            result.Words.Select(w => w.Text).Order(StringComparer.Ordinal)
        );
        Assert.All(result.Words, w => Assert.True(w.Box.IsWithinUnit()));
        Assert.Equal(result.Words.Count, result.Lines.Sum(l => l.Words.Count));
        Assert.Equal(result.Lines.Count, result.Blocks.Sum(b => b.Lines.Count));
        Assert.Empty(result.Problems);
    }

    [Fact]
    public void Ingestion_output_is_deterministic()
    {
        var bytes = File.ReadAllBytes(Fixture("pdf", "doc_dv318kjvyaqbr357cez1.pdf"));
        var a = Json.ToBytes(Ingestor.Ingest(bytes, new IngestionOptions()));
        var b = Json.ToBytes(Ingestor.Ingest(bytes, new IngestionOptions()));
        Assert.Equal(a, b);
    }

    [Fact]
    public void Raster_page_without_ocr_is_reported_not_guessed()
    {
        var result = Ingestor.Ingest(
            File.ReadAllBytes(Fixture("pdf", "doc_18maczqeaaab4ah4mnsy.pdf")),
            new IngestionOptions()
        );
        var page = Assert.Single(result.Pages);
        Assert.Equal(TextSource.None, page.Source);
        Assert.True(page.HasImages);
        Assert.Empty(result.Words);
        Assert.Contains(result.Problems, p =>
            p.Contains("OCR was not run", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Limits_reject_oversized_files()
    {
        var bytes = File.ReadAllBytes(Fixture("pdf", "doc_6d8xtcjje72vqf75gtxx.pdf"));
        var options = new IngestionOptions { Limits = new IngestionLimits { MaxFileBytes = 100 } };
        Assert.Throws<IngestionException>(() => Ingestor.Ingest(bytes, options));
    }

    [Fact]
    public void Garbage_is_rejected_without_quoting_it()
    {
        var e = Assert.Throws<IngestionException>(() =>
            Ingestor.Ingest("%PDF-1.4 secret-content"u8.ToArray(), new IngestionOptions())
        );
        Assert.DoesNotContain("secret", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Xml_einvoice_fields_equal_the_annotation()
    {
        var result = Ingestor.Ingest(
            File.ReadAllBytes(Fixture("xml", "doc_gt4g6yrgp2apyqzqwgvz.xml")),
            new IngestionOptions()
        );
        var annotation = Json.Read<DocumentAnnotation>(
            Fixture("annotations", "doc_gt4g6yrgp2apyqzqwgvz.json")
        );
        var invoice = Assert.IsType<EInvoice>(result.EInvoice);
        Assert.Equal(EInvoiceSource.Xml, invoice.Source);
        Assert.Equal("380", invoice.TypeCode);
        Assert.Equal(CiiReader.Conformance, invoice.Conformance);
        var outcomes = Evaluation.FieldComparer.Compare(annotation.Fields, invoice.Fields);
        Assert.NotEmpty(outcomes);
        Assert.All(outcomes, o => Assert.True(o.Correct, o.Path));
    }

    [Fact]
    public void Xml_with_a_dtd_is_refused()
    {
        var xml = Encoding.UTF8.GetBytes(
            "<?xml version=\"1.0\"?><!DOCTYPE a [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><a>&x;</a>"
        );
        Assert.Throws<IngestionException>(() => Ingestor.Ingest(xml, new IngestionOptions()));
    }

    [Fact]
    public void Ubl_invoice_gives_the_same_fields_as_the_same_invoice_in_cii()
    {
        var path = RepoPaths.Combine(
            "tests",
            "fixtures",
            "einvoice",
            "ubl-doc_wja5y8acp4w5mghsmrht.xml"
        );
        var ubl = Ingestor.Ingest(File.ReadAllBytes(path), new IngestionOptions());
        var cii = Ingestor.Ingest(
            File.ReadAllBytes(
                RepoPaths.Combine(
                    "tests",
                    "fixtures",
                    "einvoice",
                    "cii-doc_wja5y8acp4w5mghsmrht.xml"
                )
            ),
            new IngestionOptions()
        );
        var invoice = Assert.IsType<EInvoice>(ubl.EInvoice);
        Assert.Equal("ubl", invoice.Syntax);
        Assert.Equal("380", invoice.TypeCode);
        Assert.Equal(cii.EInvoice!.Profile, invoice.Profile);
        Assert.Empty(ubl.Problems);

        // Every value of either reader is found, equal, by the other (dates differ only in their XML text).
        Assert.All(Evaluation.FieldComparer.Compare(cii.EInvoice.Fields, invoice.Fields), o =>
            Assert.True(o.Correct, o.Path)
        );
        Assert.All(Evaluation.FieldComparer.Compare(invoice.Fields, cii.EInvoice.Fields), o =>
            Assert.True(o.Correct, o.Path)
        );
        var annotation = Json.Read<DocumentAnnotation>(
            RepoPaths.Combine(
                "tests",
                "fixtures",
                "einvoice",
                "annotation-doc_wja5y8acp4w5mghsmrht.json"
            )
        );
        Assert.All(Evaluation.FieldComparer.Compare(annotation.Fields, invoice.Fields), o =>
            Assert.True(o.Correct, o.Path)
        );
    }

    [Fact]
    public void Ubl_credit_note_reads_its_own_line_and_due_date_elements()
    {
        var xml = Encoding.UTF8.GetBytes(
            """
            <CreditNote xmlns="urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2"
                        xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"
                        xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
              <cbc:ID>GS-7</cbc:ID>
              <cbc:IssueDate>2026-02-01</cbc:IssueDate>
              <cbc:CreditNoteTypeCode>381</cbc:CreditNoteTypeCode>
              <cbc:DocumentCurrencyCode>EUR</cbc:DocumentCurrencyCode>
              <cac:PaymentMeans><cbc:PaymentDueDate>2026-02-15</cbc:PaymentDueDate></cac:PaymentMeans>
              <cac:TaxTotal><cbc:TaxAmount currencyID="EUR">1.90</cbc:TaxAmount></cac:TaxTotal>
              <cac:LegalMonetaryTotal>
                <cbc:TaxExclusiveAmount currencyID="EUR">10.00</cbc:TaxExclusiveAmount>
                <cbc:TaxInclusiveAmount currencyID="EUR">11.90</cbc:TaxInclusiveAmount>
              </cac:LegalMonetaryTotal>
              <cac:CreditNoteLine>
                <cbc:CreditedQuantity unitCode="C62">2</cbc:CreditedQuantity>
                <cbc:LineExtensionAmount currencyID="EUR">10.00</cbc:LineExtensionAmount>
                <cac:Item><cbc:Name>Saiten</cbc:Name>
                  <cac:ClassifiedTaxCategory><cbc:Percent>19</cbc:Percent></cac:ClassifiedTaxCategory></cac:Item>
                <cac:Price><cbc:PriceAmount currencyID="EUR">5.00</cbc:PriceAmount></cac:Price>
              </cac:CreditNoteLine>
            </CreditNote>
            """
        );
        var result = Ingestor.Ingest(xml, new IngestionOptions());
        var invoice = Assert.IsType<EInvoice>(result.EInvoice);
        Assert.Equal("381", invoice.TypeCode);
        var f = invoice.Fields;
        Assert.Equal(
            new DateOnly(2026, 2, 15),
            Assert.IsType<FieldValue<DateOnly>.Present>(f.DueDate).Value
        );
        Assert.Equal(
            new Money(1190, Currency.Eur),
            Assert.IsType<FieldValue<Money>.Present>(f.GrossTotal).Value
        );
        Assert.Equal(
            new Money(190, Currency.Eur),
            Assert.IsType<FieldValue<Money>.Present>(f.VatTotal).Value
        );
        var line = Assert.Single(f.LineItems);
        Assert.Equal(2m, Assert.IsType<FieldValue<decimal>.Present>(line.Quantity).Value);
        Assert.Equal(0.19m, Assert.IsType<FieldValue<decimal>.Present>(line.VatRate).Value);
        Assert.IsType<FieldValue<string>.Absent>(f.IssuerName);
    }

    [Fact]
    public void Unknown_xml_is_reported_not_guessed()
    {
        var result = Ingestor.Ingest(
            Encoding.UTF8.GetBytes("<Order xmlns=\"urn:example\"/>"),
            new IngestionOptions()
        );
        Assert.Null(result.EInvoice);
        Assert.Contains(result.Problems, p =>
            p.Contains("not a known e-invoice", StringComparison.Ordinal)
        );
    }

    [Fact]
    public void Embedded_einvoice_is_found_and_checked_against_the_text()
    {
        // Build a hybrid from fixture files: the native invoice and an XML of the same invoice.
        var pdf = File.ReadAllBytes(Fixture("pdf", "doc_6d8xtcjje72vqf75gtxx.pdf"));
        var xml = File.ReadAllBytes(Fixture("xml", "doc_gt4g6yrgp2apyqzqwgvz.xml"));
        var hybrid = Dataset.HybridPdf.Embed(pdf, xml);
        var result = Ingestor.Ingest(hybrid, new IngestionOptions());
        var invoice = Assert.IsType<EInvoice>(result.EInvoice);
        Assert.Equal(EInvoiceSource.EmbeddedXml, invoice.Source);
        Assert.Equal(Dataset.HybridPdf.AttachmentName, invoice.AttachmentName);
        // The XML belongs to another invoice, so its values are not in the PDF text.
        Assert.Contains(result.Discrepancies, d => d.Field == "gross_total");
        Assert.Contains(result.Discrepancies, d => d.Field == "document_number");
    }

    [Fact]
    public void Amount_and_date_forms_cover_german_and_english_printing()
    {
        var forms = DiscrepancyCheck.AmountForms(new Money(157095, Currency.Eur)).ToList();
        Assert.Contains("1.570,95", forms);
        Assert.Contains("1,570.95", forms);
        Assert.Contains("1570,95", forms);
        var dates = DiscrepancyCheck.DateForms(new DateOnly(2026, 3, 5)).ToList();
        Assert.Contains("05.03.2026", dates);
        Assert.Contains("5.märz2026", dates);
        Assert.Contains("march5,2026", dates);
    }

    [Fact]
    public void Pdfium_renders_a_fixture_page_with_the_expected_size()
    {
        var bytes = File.ReadAllBytes(Fixture("pdf", "doc_6d8xtcjje72vqf75gtxx.pdf"));
        using var renderer = PdfiumRenderer.Open(bytes);
        Assert.Equal(1, renderer.PageCount);
        var (w, h) = renderer.PageSize(1);
        Assert.Equal(595, w, 0.5);
        Assert.Equal(842, h, 0.5);
        var (pw, ph, dpi) = PdfiumRenderer.PixelSize(w, h, 72, 40_000_000);
        Assert.Equal((595, 842, 72.0), (pw, ph, dpi));
        var page = renderer.Render(1, pw, ph);
        Assert.Contains(page.Bgra, b => b < 128);
    }

    [Fact]
    public void Pixel_size_respects_the_pixel_limit()
    {
        var (w, h, dpi) = PdfiumRenderer.PixelSize(595, 842, 600, 1_000_000);
        Assert.True((long)w * h <= 1_001_000);
        Assert.True(dpi < 600);
    }

    [Fact]
    public void Convex_hull_and_minimum_area_rectangle_of_a_rotated_box()
    {
        var rect = new RotatedRect(50, 40, 60, 10, 0.2);
        var hull = OcrGeometry.ConvexHull([.. rect.Corners(), new Point2(50, 40)]);
        Assert.Equal(4, hull.Count);
        var found = OcrGeometry.MinAreaRect(hull);
        Assert.Equal(50, found.Cx, 6);
        Assert.Equal(40, found.Cy, 6);
        Assert.Equal(60, found.Width, 6);
        Assert.Equal(10, found.Height, 6);
        Assert.Equal(0.2, found.Angle, 6);
    }

    [Fact]
    public void Rectangle_axis_is_normalized_to_the_side_closest_to_horizontal()
    {
        var r = OcrGeometry.Normalize(new RotatedRect(0, 0, 10, 60, Math.PI / 2 - 0.1));
        Assert.Equal(60, r.Width, 6);
        Assert.Equal(10, r.Height, 6);
        Assert.Equal(-0.1, r.Angle, 6);
        Assert.True(r.Contains(25, -2.5));
    }

    [Fact]
    public void Ocr_words_become_layout_elements_in_page_space()
    {
        var image = new RenderedPage(600, 800, new byte[600 * 800 * 4]);
        var word = new OcrWord(
            "Summe",
            new Point2(60, 100),
            new Point2(120, 100),
            new Point2(120, 120),
            new Point2(60, 120),
            0.97
        );
        var g = Ingestor.FromOcr(word, image, 300, 400);
        Assert.True(g.IsWord);
        Assert.Equal(new BBox(0.1, 0.125, 0.2, 0.15), g.Box);
        Assert.Equal(30, g.StartX, 6);
        Assert.Equal(400 - 60, g.StartY, 6);
        Assert.Null(g.Quad);
    }
}

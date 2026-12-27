using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using MusicianTax.Ingestion.EInvoices;
using MusicianTax.Ingestion.Layout;
using MusicianTax.Ingestion.Ocr;
using MusicianTax.Ingestion.Pdf;
using MusicianTax.Schema;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace MusicianTax.Ingestion;

/// <summary>
/// Turns one file into an <see cref="IngestedDocument"/> (DESIGN.md §7.3): structured XML
/// first, then the text layer, then OCR, with provenance for every word.
/// </summary>
public static class Ingestor
{
    /// <summary>The version of the ingestion code; the OCR engine's name is appended.</summary>
    public const string Version = "1.0.0";

    /// <summary>The pipeline version for a set of options (part of the cache key).</summary>
    public static string PipelineVersion(IngestionOptions options) =>
        $"{Version}+{options.Ocr?.Name ?? "no-ocr"}";

    /// <summary>Ingest a file. Throws <see cref="IngestionException"/> if it cannot be read at all.</summary>
    public static IngestedDocument Ingest(
        byte[] bytes,
        IngestionOptions options,
        CancellationToken cancellationToken = default
    )
    {
        var limits = options.Limits;
        if (bytes.Length > limits.MaxFileBytes)
        {
            throw new IngestionException($"The file is larger than {limits.MaxFileBytes} bytes.");
        }

        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        return Sniff(bytes) switch
        {
            SourceKind.Pdf => IngestPdf(bytes, sha, options, cancellationToken),
            SourceKind.Xml => IngestXml(bytes, sha, options),
            _ => throw new IngestionException("The file is neither a PDF nor XML."),
        };
    }

    /// <summary>The kind of a file by its first bytes, or null.</summary>
    public static SourceKind? Sniff(ReadOnlySpan<byte> bytes)
    {
        var head = bytes[..Math.Min(bytes.Length, 1024)];
        if (head.IndexOf("%PDF-"u8) >= 0)
        {
            return SourceKind.Pdf;
        }

        var i = 0;
        if (head.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
        {
            i = 3;
        }

        while (i < head.Length && head[i] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
        {
            i++;
        }

        return i < head.Length && head[i] == (byte)'<' ? SourceKind.Xml : null;
    }

    /// <summary>
    /// The pages of a PDF that need OCR (by the same rule as <see cref="Ingest"/>), rendered as
    /// OCR would see them. For running external engines on identical images.
    /// </summary>
    public static IEnumerable<(int Page, RenderedPage Image, double Dpi)> PagesForOcr(
        byte[] bytes,
        IngestionOptions options
    )
    {
        using var pdf = PdfTextLayer.Open(bytes);
        PdfiumRenderer? renderer = null;
        try
        {
            for (
                var number = 1;
                number <= Math.Min(pdf.NumberOfPages, options.Limits.MaxPages);
                number++
            )
            {
                var page = pdf.GetPage(number);
                var glyphs = PdfTextLayer.Glyphs(page).Count;
                if (glyphs >= options.MinTextChars || page.NumberOfImages == 0)
                {
                    continue;
                }

                renderer ??= PdfiumRenderer.Open(bytes);
                var (pw, ph, dpi) = PdfiumRenderer.PixelSize(
                    page.Width,
                    page.Height,
                    options.OcrDpi,
                    options.Limits.MaxPagePixels
                );
                yield return (number, renderer.Render(number, pw, ph), dpi);
            }
        }
        finally
        {
            renderer?.Dispose();
        }
    }

    private static IngestedDocument IngestXml(byte[] bytes, string sha, IngestionOptions options)
    {
        var problems = new List<string>();
        var doc = CiiReader.Load(bytes, options.Limits.MaxXmlBytes);
        EInvoice? invoice = null;
        switch (CiiReader.Kind(doc))
        {
            case CiiReader.XmlKind.Cii:
                invoice = CiiReader.Read(doc, EInvoiceSource.Xml, null, problems);
                break;
            case CiiReader.XmlKind.Ubl:
                invoice = UblReader.Read(doc, EInvoiceSource.Xml, null, problems);
                break;
            default:
                problems.Add("The XML is not a known e-invoice syntax.");
                break;
        }

        return new IngestedDocument
        {
            PipelineVersion = PipelineVersion(options),
            SourceSha256 = sha,
            SourceKind = SourceKind.Xml,
            FileSize = bytes.Length,
            Pages = [],
            Words = [],
            Lines = [],
            Blocks = [],
            EInvoice = invoice,
            Discrepancies = [],
            Problems = problems,
        };
    }

    private static IngestedDocument IngestPdf(
        byte[] bytes,
        string sha,
        IngestionOptions options,
        CancellationToken cancellationToken
    )
    {
        var limits = options.Limits;
        var problems = new List<string>();
        using var pdf = PdfTextLayer.Open(bytes);
        if (pdf.NumberOfPages > limits.MaxPages)
        {
            throw new IngestionException($"The PDF has more than {limits.MaxPages} pages.");
        }

        var invoice = EmbeddedInvoice(pdf, options, problems);
        PdfiumRenderer? renderer = null;
        var pages = new List<IngestedPage>();
        var words = new List<IngestedWord>();
        var lines = new List<IngestedLine>();
        var blocks = new List<IngestedBlock>();
        try
        {
            for (var number = 1; number <= pdf.NumberOfPages; number++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var clock = Stopwatch.StartNew();
                Page page;
                try
                {
                    page = pdf.GetPage(number);
                }
                catch (Exception e)
                    when (e is not OutOfMemoryException and not OperationCanceledException)
                {
                    problems.Add($"Page {number} cannot be read ({e.GetType().Name}).");
                    pages.Add(EmptyPage(number, 0, 0, 0, hasImages: false));
                    continue;
                }

                var (w, h) = (page.Width, page.Height);
                var rotation = ((page.Rotation.Value % 360) + 360) % 360;
                var hasImages = page.NumberOfImages > 0;
                var glyphs = PdfTextLayer.Glyphs(page);
                var source = TextSource.PdfText;
                RasterInfo? raster = null;
                if (glyphs.Count < options.MinTextChars && (hasImages || glyphs.Count == 0))
                {
                    source = TextSource.None;
                    glyphs = [];
                    if (!hasImages)
                    {
                        // An empty page: nothing to recognize.
                    }
                    else if (options.Ocr is null)
                    {
                        problems.Add($"Page {number} is a scan; OCR was not run.");
                    }
                    else
                    {
                        renderer ??= PdfiumRenderer.Open(bytes);
                        var (pw, ph, dpi) = PdfiumRenderer.PixelSize(
                            w,
                            h,
                            options.OcrDpi,
                            limits.MaxPagePixels
                        );
                        var image = renderer.Render(number, pw, ph);
                        CheckTime(clock, limits, number);
                        var ocr = options.Ocr.Recognize(image, cancellationToken);
                        glyphs = [.. ocr.Select(o => FromOcr(o, image, w, h))];
                        source = TextSource.Ocr;
                        raster = new RasterInfo((int)Math.Round(dpi), pw, ph);
                    }
                }

                CheckTime(clock, limits, number);
                pages.Add(
                    new IngestedPage
                    {
                        Index = number,
                        WidthPt = Math.Round(w, 3),
                        HeightPt = Math.Round(h, 3),
                        Rotation = rotation,
                        Source = source,
                        HasImages = hasImages,
                        Raster = raster,
                    }
                );
                AddLayout(number, source, TextLayout.Lay(glyphs, w, h), words, lines, blocks);
            }
        }
        finally
        {
            renderer?.Dispose();
        }

        var discrepancies = invoice is null ? [] : DiscrepancyCheck.Check(invoice, words);
        return new IngestedDocument
        {
            PipelineVersion = PipelineVersion(options),
            SourceSha256 = sha,
            SourceKind = SourceKind.Pdf,
            FileSize = bytes.Length,
            Pages = pages,
            Words = words,
            Lines = lines,
            Blocks = blocks,
            EInvoice = invoice,
            Discrepancies = discrepancies,
            Problems = problems,
        };
    }

    private static void CheckTime(Stopwatch clock, IngestionLimits limits, int page)
    {
        if (clock.Elapsed > limits.PageTimeout)
        {
            throw new IngestionException(
                $"Page {page} took longer than {limits.PageTimeout.TotalSeconds:F0} s."
            );
        }
    }

    private static IngestedPage EmptyPage(
        int number,
        double w,
        double h,
        int rotation,
        bool hasImages
    ) =>
        new()
        {
            Index = number,
            WidthPt = w,
            HeightPt = h,
            Rotation = rotation,
            Source = TextSource.None,
            HasImages = hasImages,
        };

    /// <summary>An e-invoice embedded in the PDF, if there is one (the first CII or UBL attachment by name).</summary>
    private static EInvoice? EmbeddedInvoice(
        PdfDocument pdf,
        IngestionOptions options,
        List<string> problems
    )
    {
        IReadOnlyList<UglyToad.PdfPig.Content.EmbeddedFile>? files;
        try
        {
            if (!pdf.Advanced.TryGetEmbeddedFiles(out files))
            {
                return null;
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            problems.Add($"The embedded files cannot be read ({e.GetType().Name}).");
            return null;
        }

        foreach (var file in files.OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            var name = file.Name ?? "";
            if (!name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            try
            {
                var bytes = file.Bytes.ToArray();
                var doc = CiiReader.Load(bytes, options.Limits.MaxXmlBytes);
                switch (CiiReader.Kind(doc))
                {
                    case CiiReader.XmlKind.Cii:
                        return CiiReader.Read(
                            doc,
                            EInvoiceSource.EmbeddedXml,
                            SafeName(name),
                            problems
                        );
                    case CiiReader.XmlKind.Ubl:
                        return UblReader.Read(
                            doc,
                            EInvoiceSource.EmbeddedXml,
                            SafeName(name),
                            problems
                        );
                }
            }
            catch (IngestionException e)
            {
                problems.Add($"An embedded XML file cannot be read: {e.Message}");
            }
        }

        return null;
    }

    /// <summary>An attachment name for the record: only harmless characters, at most 64.</summary>
    private static string SafeName(string name)
    {
        var clean = new string([
            .. name.Where(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'),
        ]);
        return clean.Length > 64 ? clean[..64] : clean;
    }

    /// <summary>An OCR word as a layout element in display space (points, y up).</summary>
    internal static Glyph FromOcr(OcrWord o, RenderedPage image, double widthPt, double heightPt)
    {
        var sx = widthPt / image.Width;
        var sy = heightPt / image.Height;
        (double X, double Y) Pt(Point2 p) => (p.X * sx, heightPt - (p.Y * sy));
        Point2 N(Point2 p) => new(p.X / image.Width, p.Y / image.Height);
        var bl = Pt(o.P3);
        var br = Pt(o.P2);
        var tl = Pt(o.P0);
        var tr = Pt(o.P1);
        var height =
            (
                Math.Sqrt(((tl.X - bl.X) * (tl.X - bl.X)) + ((tl.Y - bl.Y) * (tl.Y - bl.Y)))
                + Math.Sqrt(((tr.X - br.X) * (tr.X - br.X)) + ((tr.Y - br.Y) * (tr.Y - br.Y)))
            ) / 2;
        var quad = new Quad(N(o.P0), N(o.P1), N(o.P2), N(o.P3));
        var angle = Math.Abs(Math.Atan2(br.Y - bl.Y, br.X - bl.X) * 180 / Math.PI);
        // The size of the text: OCR boxes include ascenders and descenders, about 1.2 em.
        return new Glyph(
            o.Text,
            bl.X,
            bl.Y,
            br.X,
            br.Y,
            Math.Max(height / 1.2, 0.5),
            quad.Bounds().ClipToUnit(),
            angle > TextLayout.UprightDegrees ? quad : null,
            null,
            o.Confidence,
            IsWord: true
        );
    }

    private static void AddLayout(
        int page,
        TextSource source,
        IReadOnlyList<LaidBlock> laid,
        List<IngestedWord> words,
        List<IngestedLine> lines,
        List<IngestedBlock> blocks
    )
    {
        var wordIndex = 0;
        var lineIndex = 0;
        for (var b = 0; b < laid.Count; b++)
        {
            var blockId = Id(page, 'b', b);
            var lineIds = new List<string>();
            foreach (var line in laid[b].Lines)
            {
                var lineId = Id(page, 'l', lineIndex++);
                lineIds.Add(lineId);
                var wordIds = new List<string>();
                foreach (var word in line.Words)
                {
                    var wordId = Id(page, 'w', wordIndex++);
                    wordIds.Add(wordId);
                    words.Add(
                        new IngestedWord
                        {
                            Id = wordId,
                            Page = page,
                            Text = word.Text,
                            Box = word.Box,
                            Quad = word.Quad,
                            Source = source,
                            Confidence = word.Confidence,
                            Font = word.Font,
                            Line = lineId,
                        }
                    );
                }

                lines.Add(
                    new IngestedLine
                    {
                        Id = lineId,
                        Page = page,
                        Words = wordIds,
                        Box = line.Box,
                        Angle = line.AngleDegrees,
                        Block = blockId,
                    }
                );
            }

            blocks.Add(
                new IngestedBlock
                {
                    Id = blockId,
                    Page = page,
                    Lines = lineIds,
                    Box = laid[b].Box.ClipToUnit().Rounded(),
                }
            );
        }
    }

    private static string Id(int page, char kind, int index) =>
        string.Create(CultureInfo.InvariantCulture, $"p{page}:{kind}{index}");
}

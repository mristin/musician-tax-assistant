using MusicianTax.Ingestion.Pdf;

namespace MusicianTax.Desktop.Services;

/// <summary>A drawn page: BGRA pixels (premultiplied, top row first).</summary>
public sealed record PageImage(int Width, int Height, byte[] Bgra);

/// <summary>Draws the pages of a stored PDF with PDFium for the document view.</summary>
public static class PageRenderer
{
    /// <summary>Pixels per page at most (about A4 at 150 dpi).</summary>
    public const long MaxPixels = 2_300_000;

    /// <summary>The pages of <paramref name="pdf"/> (at most <paramref name="maxPages"/>), or none if it is not a PDF.</summary>
    public static IReadOnlyList<PageImage> Render(byte[] pdf, double dpi = 150, int maxPages = 8)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        if (pdf.Length < 5 || pdf[0] != (byte)'%' || pdf[1] != (byte)'P')
        {
            return [];
        }

        using var renderer = PdfiumRenderer.Open(pdf);
        var pages = new List<PageImage>();
        for (var p = 1; p <= Math.Min(renderer.PageCount, maxPages); p++)
        {
            var (w, h) = renderer.PageSize(p);
            var (pw, ph, _) = PdfiumRenderer.PixelSize(w, h, dpi, MaxPixels);
            var page = renderer.Render(p, pw, ph);
            pages.Add(new PageImage(page.Width, page.Height, page.Bgra));
        }

        return pages;
    }
}

using MusicianTax.Ingestion.Layout;
using MusicianTax.Schema;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace MusicianTax.Ingestion.Pdf;

/// <summary>Reads the text layer of PDF pages with PdfPig (DESIGN.md §7.3.3).</summary>
internal static class PdfTextLayer
{
    /// <summary>Open a PDF for reading; parser messages (which may quote content) are not passed on.</summary>
    public static PdfDocument Open(byte[] pdf)
    {
        try
        {
            return PdfDocument.Open(pdf, new ParsingOptions { UseLenientParsing = true });
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw new IngestionException(
                $"The file is not a readable PDF ({e.GetType().Name}).",
                e
            );
        }
    }

    /// <summary>The glyphs of a page in display space, without whitespace.</summary>
    public static List<Glyph> Glyphs(Page page)
    {
        var w = page.Width;
        var h = page.Height;
        var result = new List<Glyph>(page.Letters.Count);
        foreach (var l in page.Letters)
        {
            if (string.IsNullOrWhiteSpace(l.Value) || l.Value.All(char.IsControl))
            {
                continue;
            }

            var r = l.GlyphRectangleLoose;
            var box = PdfCoordinates.FromPdfUserSpace(r.Left, r.Bottom, r.Right, r.Top, w, h);
            var (sx, sy, ex, ey) = (
                l.StartBaseLine.X,
                l.StartBaseLine.Y,
                l.EndBaseLine.X,
                l.EndBaseLine.Y
            );
            if (Math.Abs(ex - sx) + Math.Abs(ey - sy) < 1e-9)
            {
                // No advance (e.g. some Type 3 fonts): use the direction of the orientation.
                var a = l.TextOrientation switch
                {
                    TextOrientation.Rotate90 => Math.PI / 2,
                    TextOrientation.Rotate180 => Math.PI,
                    TextOrientation.Rotate270 => -Math.PI / 2,
                    _ => 0,
                };
                var adv = Math.Max(r.Width, 0.01);
                (ex, ey) = (sx + (adv * Math.Cos(a)), sy + (adv * Math.Sin(a)));
            }

            var size = l.PointSize > 0 ? l.PointSize : Math.Max(r.Height, 1);
            Quad? quad = null;
            if (r.Rotation is var rot && Math.Abs(rot) > TextLayout.UprightDegrees)
            {
                Point2 N(UglyToad.PdfPig.Core.PdfPoint p) => new(p.X / w, 1 - (p.Y / h));
                quad = new Quad(N(r.TopLeft), N(r.TopRight), N(r.BottomRight), N(r.BottomLeft));
            }

            var fontName = l.FontName ?? "";
            result.Add(
                new Glyph(
                    l.Value,
                    sx,
                    sy,
                    ex,
                    ey,
                    size,
                    box,
                    quad,
                    new FontInfo(
                        StripSubsetPrefix(fontName),
                        Math.Round(size, 2),
                        fontName.Contains("Bold", StringComparison.OrdinalIgnoreCase)
                            || fontName.Contains("Black", StringComparison.OrdinalIgnoreCase)
                            || fontName.Contains("Heavy", StringComparison.OrdinalIgnoreCase)
                    ),
                    1.0,
                    IsWord: false
                )
            );
        }

        return result;
    }

    /// <summary>Remove the <c>ABCDEF+</c> prefix of subset fonts.</summary>
    internal static string StripSubsetPrefix(string name) =>
        name.Length > 7 && name[6] == '+' && name[..6].All(char.IsAsciiLetterUpper)
            ? name[7..]
            : name;
}

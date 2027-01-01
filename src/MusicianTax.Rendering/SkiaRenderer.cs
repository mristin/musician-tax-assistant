using SkiaSharp;

namespace MusicianTax.Rendering;

/// <summary>The content of one page of an output PDF.</summary>
public abstract record PdfPageContent(PageSize Size);

/// <summary>A page drawn from vector draw operations (with a text layer).</summary>
public sealed record NativePage(PageSize Size, int LayoutPage) : PdfPageContent(Size);

/// <summary>A page that is only an image (no text layer).</summary>
public sealed record RasterPage(PageSize Size, SKBitmap Image) : PdfPageContent(Size);

/// <summary>
/// Draws a <see cref="Layout"/> with Skia, either onto a PDF canvas (native text PDF) or onto
/// a raster surface. Both use the same drawing code, so token boxes are exact for both.
/// </summary>
public sealed class SkiaRenderer
{
    /// <summary>Fixed PDF timestamps: generated files must not depend on the clock.</summary>
    public static readonly DateTime FixedTimestamp = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly FontRegistry _fonts;

    public SkiaRenderer(FontRegistry fonts) => _fonts = fonts;

    /// <summary>Render a PDF whose pages are native or raster.</summary>
    public byte[] RenderPdf(
        Layout layout,
        IReadOnlyList<PdfPageContent> pages,
        string title,
        int jpegQuality = 101
    )
    {
        using var stream = new MemoryStream();
        var metadata = new SKDocumentPdfMetadata
        {
            Title = title,
            Author = "MUSTER",
            Subject = "Synthetic document (MUSTER · SYNTHETISCH)",
            Keywords = "SYNTHETIC",
            Creator = "mtax synth",
            Producer = "mtax synth",
            Creation = FixedTimestamp,
            Modified = FixedTimestamp,
            RasterDpi = 72,
            EncodingQuality = jpegQuality,
            PdfA = false,
        };
        using (var doc = SKDocument.CreatePdf(stream, metadata))
        {
            foreach (var page in pages)
            {
                var canvas = doc.BeginPage((float)page.Size.Width, (float)page.Size.Height);
                switch (page)
                {
                    case NativePage n:
                        canvas.Clear(SKColors.White);
                        Draw(canvas, layout, n.LayoutPage);
                        break;
                    case RasterPage r:
                        using (var image = SKImage.FromBitmap(r.Image))
                        {
                            canvas.DrawImage(
                                image,
                                new SKRect(0, 0, (float)r.Size.Width, (float)r.Size.Height),
                                new SKSamplingOptions(SKFilterMode.Linear)
                            );
                        }

                        break;
                }

                doc.EndPage();
            }

            doc.Close();
        }

        var pdf = stream.ToArray();
        FixTimeZone(pdf);
        return pdf;
    }

    /// <summary>
    /// Overwrite the UTC offset of the PDF timestamps. SkiaSharp writes the offset of the
    /// machine's time zone whatever the <see cref="DateTime.Kind"/>, so the bytes would depend on
    /// where the file is generated. The offset has a fixed width, so no PDF offset moves.
    /// </summary>
    private static void FixTimeZone(byte[] pdf)
    {
        // Central European Time, as in the checked-in fixture and the published corpora.
        var offset = "+01'00'"u8;
        foreach (
            var key in (string[])["/CreationDate (D:20260101000000", "/ModDate (D:20260101000000"]
        )
        {
            var prefix = System.Text.Encoding.ASCII.GetBytes(key);
            var at = pdf.AsSpan().LastIndexOf(prefix);
            var end = at + prefix.Length + offset.Length;
            if (at < 0 || end >= pdf.Length || pdf[end] != (byte)')')
            {
                throw new InvalidOperationException($"Unexpected PDF timestamp: {key}");
            }

            offset.CopyTo(pdf.AsSpan(at + prefix.Length));
        }
    }

    /// <summary>Render all pages natively.</summary>
    public byte[] RenderNativePdf(Layout layout, string title) =>
        RenderPdf(
            layout,
            [.. layout.Pages.Select((p, i) => (PdfPageContent)new NativePage(p, i + 1))],
            title
        );

    /// <summary>Rasterize one page (1-based) at <paramref name="dpi"/>.</summary>
    public SKBitmap RenderRaster(Layout layout, int page, int dpi)
    {
        var size = layout.Pages[page - 1];
        var (w, h) = PixelSize(size, dpi);
        var bitmap = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.White);
        canvas.Scale((float)(dpi / 72.0));
        Draw(canvas, layout, page);
        canvas.Flush();
        return bitmap;
    }

    public static (int W, int H) PixelSize(PageSize size, int dpi) =>
        (
            (int)Math.Round(size.Width * dpi / 72.0, MidpointRounding.AwayFromZero),
            (int)Math.Round(size.Height * dpi / 72.0, MidpointRounding.AwayFromZero)
        );

    private void Draw(SKCanvas canvas, Layout layout, int page)
    {
        using var paint = new SKPaint { IsAntialias = true };
        foreach (var op in layout.Ops)
        {
            if (op.Page != page)
            {
                continue;
            }

            switch (op)
            {
                case TextOp t:
                {
                    using var font = _fonts.CreateFont(t.Font, t.Size);
                    paint.Style = SKPaintStyle.Fill;
                    paint.Color = SKColor.Parse(t.Color);
                    canvas.DrawText(
                        t.Text,
                        (float)t.X,
                        (float)t.Baseline,
                        SKTextAlign.Left,
                        font,
                        paint
                    );
                    break;
                }

                case LineOp l:
                    paint.Style = SKPaintStyle.Stroke;
                    paint.StrokeWidth = (float)l.Width;
                    paint.Color = SKColor.Parse(l.Color);
                    canvas.DrawLine((float)l.X1, (float)l.Y1, (float)l.X2, (float)l.Y2, paint);
                    break;
                case RectOp r:
                    var rect = new SKRect(
                        (float)r.X,
                        (float)r.Y,
                        (float)(r.X + r.W),
                        (float)(r.Y + r.H)
                    );
                    if (r.Fill is { } fill)
                    {
                        paint.Style = SKPaintStyle.Fill;
                        paint.Color = SKColor.Parse(fill);
                        canvas.DrawRect(rect, paint);
                    }

                    if (r.Stroke is { } stroke)
                    {
                        paint.Style = SKPaintStyle.Stroke;
                        paint.StrokeWidth = (float)r.StrokeWidth;
                        paint.Color = SKColor.Parse(stroke);
                        canvas.DrawRect(rect, paint);
                    }

                    break;
                case CircleOp c:
                    if (c.Fill is { } cfill)
                    {
                        paint.Style = SKPaintStyle.Fill;
                        paint.Color = SKColor.Parse(cfill);
                        canvas.DrawCircle((float)c.Cx, (float)c.Cy, (float)c.R, paint);
                    }

                    if (c.Stroke is { } cstroke)
                    {
                        paint.Style = SKPaintStyle.Stroke;
                        paint.StrokeWidth = (float)c.StrokeWidth;
                        paint.Color = SKColor.Parse(cstroke);
                        canvas.DrawCircle((float)c.Cx, (float)c.Cy, (float)c.R, paint);
                    }

                    break;
                case PolylineOp p:
                {
                    paint.Style = SKPaintStyle.Stroke;
                    paint.StrokeWidth = (float)p.Width;
                    paint.StrokeCap = SKStrokeCap.Round;
                    paint.Color = SKColor.Parse(p.Color);
                    using var path = new SKPath();
                    path.MoveTo((float)p.Points[0].X, (float)p.Points[0].Y);
                    foreach (var (x, y) in p.Points.Skip(1))
                    {
                        path.LineTo((float)x, (float)y);
                    }

                    canvas.DrawPath(path, paint);
                    break;
                }
            }
        }
    }
}

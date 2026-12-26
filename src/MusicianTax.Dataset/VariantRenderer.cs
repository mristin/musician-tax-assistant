using MusicianTax.Degradation;
using MusicianTax.Rendering;
using MusicianTax.Schema;
using MusicianTax.Synthesis;
using SkiaSharp;

namespace MusicianTax.Dataset;

/// <summary>A rendered variant (scan, clean raster or mixed) of a clean document.</summary>
public sealed record RenderedVariant(
    DocumentAnnotation Annotation,
    byte[] Pdf,
    DocumentKind Kind,
    DegradationRecord Degradation,
    IReadOnlyList<SKBitmap> PageImages,
    IReadOnlyList<string> InkProblems
);

/// <summary>Renders variants of clean documents and transforms their annotations.</summary>
public sealed class VariantRenderer
{
    private readonly DocumentRenderer _renderer;
    private readonly ulong _seed;
    private readonly int _dpi;

    public VariantRenderer(DocumentRenderer renderer, ulong seed, int dpi)
    {
        _renderer = renderer;
        _seed = seed;
        _dpi = dpi;
    }

    public RenderedVariant Render(RenderedDocument parent, VariantSpec v)
    {
        var rng = Rng.For(_seed, $"variant/{v.Id}");
        var layout = parent.Layout;
        var cleanTokens = AnnotationBuilder.Tokens(layout, _renderer.Fonts, v.Id);
        var severity = v.Kind == VariantKind.RasterClean ? SeverityTier.None : v.Severity;
        var p = Degrader.Sample(severity, rng.Child("params"));
        var pageCount = layout.Pages.Count;
        var pages = new List<PageAnnotation>();
        var contents = new List<PdfPageContent>();
        var images = new List<SKBitmap>();
        var transforms = new List<Homography>();
        var tokens = new List<TokenAnnotation>();
        var ink = new List<string>();
        for (var page = 1; page <= pageCount; page++)
        {
            var size = layout.Pages[page - 1];
            var raster = v.Kind != VariantKind.Mixed || page % 2 == 0 || pageCount == 1;
            var pageTokens = cleanTokens.Where(t => t.Page == page).ToList();
            if (!raster)
            {
                pages.Add(
                    new PageAnnotation
                    {
                        Index = page,
                        WidthPt = Math.Round(size.Width, 3),
                        HeightPt = Math.Round(size.Height, 3),
                        Kind = PageKind.Native,
                    }
                );
                contents.Add(new NativePage(size, page));
                transforms.Add(Homography.Identity);
                tokens.AddRange(pageTokens);
                continue;
            }

            using var clean = _renderer.Skia.RenderRaster(layout, page, _dpi);
            ink.AddRange(
                InkCheck
                    .Check(clean, layout, page, pageTokens)
                    .Select(s => $"{InkCheck.Prefix}{v.Id} p{page}: {s}")
            );
            var h = Degrader.Geometry(p, size.Height / size.Width);
            var degraded = Degrader.Apply(clean, p, h, rng.Child($"page/{page}"));
            images.Add(degraded);
            contents.Add(new RasterPage(size, degraded));
            transforms.Add(h);
            pages.Add(
                new PageAnnotation
                {
                    Index = page,
                    WidthPt = Math.Round(size.Width, 3),
                    HeightPt = Math.Round(size.Height, 3),
                    WidthPx = degraded.Width,
                    HeightPx = degraded.Height,
                    Dpi = _dpi,
                    Kind = PageKind.Raster,
                    TransformFromParent = h,
                }
            );
            var identity = h == Homography.Identity || h.M.SequenceEqual(Homography.Identity.M);
            foreach (var t in pageTokens)
            {
                if (identity)
                {
                    tokens.Add(
                        t with
                        {
                            Visibility =
                                severity == SeverityTier.None
                                    ? Visibility.Visible
                                    : Degrader.TokenVisibility(
                                        t.Box,
                                        h.Apply(t.Box),
                                        degraded.Height,
                                        p
                                    ),
                        }
                    );
                    continue;
                }

                var quad = h.Apply(t.Box).Rounded();
                tokens.Add(
                    t with
                    {
                        Quad = quad,
                        Box = Clamp(quad.Bounds()).Rounded(),
                        Visibility = Degrader.TokenVisibility(t.Box, quad, degraded.Height, p),
                    }
                );
            }
        }

        var kind =
            pages.All(x => x.Kind == PageKind.Raster) ? DocumentKind.Raster
            : pages.Any(x => x.Kind == PageKind.Raster) ? DocumentKind.Mixed
            : DocumentKind.Native;
        var annotation = AnnotationBuilder.Build(
            parent.Spec,
            v.Id,
            pages,
            tokens,
            parent.Annotation.HardCases
        );
        var pdf = _renderer.Skia.RenderPdf(
            layout,
            contents,
            DocumentRenderer.Title(parent.Spec),
            jpegQuality: severity == SeverityTier.None ? 92 : 85
        );
        var record = new DegradationRecord(severity, p.ToOps(), transforms);
        return new RenderedVariant(annotation, pdf, kind, record, images, ink);
    }

    private static BBox Clamp(BBox b)
    {
        var x0 = Math.Clamp(b.X0, 0, 1);
        var y0 = Math.Clamp(b.Y0, 0, 1);
        var x1 = Math.Clamp(b.X1, 0, 1);
        var y1 = Math.Clamp(b.Y1, 0, 1);
        return new BBox(x0, y0, Math.Max(x0, x1), Math.Max(y0, y1));
    }
}

/// <summary>
/// Raster ink checks (DESIGN.md §6.8): every token box must contain ink, and ink outside all
/// token boxes and graphics must stay below a threshold.
/// </summary>
public static class InkCheck
{
    /// <summary>Maximum share of dark pixels outside all boxes and graphics.</summary>
    public const double MaxStrayInk = 0.005;

    /// <summary>The prefix of ink problems among the generation problems.</summary>
    public const string Prefix = "ink: ";

    public static List<string> Check(
        SKBitmap clean,
        Layout layout,
        int page,
        IReadOnlyList<TokenAnnotation> tokens
    )
    {
        var problems = new List<string>();
        var w = clean.Width;
        var h = clean.Height;
        var px = clean.GetPixelSpan().ToArray();
        int Lum(int x, int y)
        {
            var o = ((y * w) + x) * 4;
            return ((px[o] * 299) + (px[o + 1] * 587) + (px[o + 2] * 114)) / 1000;
        }

        var covered = new bool[w * h];
        void Cover(double l, double t, double r, double b, int pad)
        {
            var x0 = Math.Max(0, (int)Math.Floor(l) - pad);
            var y0 = Math.Max(0, (int)Math.Floor(t) - pad);
            var x1 = Math.Min(w - 1, (int)Math.Ceiling(r) + pad);
            var y1 = Math.Min(h - 1, (int)Math.Ceiling(b) + pad);
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    covered[(y * w) + x] = true;
                }
            }
        }

        foreach (var t in tokens)
        {
            var x0 = (int)Math.Floor(t.Box.X0 * w);
            var y0 = (int)Math.Floor(t.Box.Y0 * h);
            var x1 = Math.Min(w - 1, (int)Math.Ceiling(t.Box.X1 * w));
            var y1 = Math.Min(h - 1, (int)Math.Ceiling(t.Box.Y1 * h));
            int min = 255,
                max = 0;
            for (var y = Math.Max(0, y0); y <= y1; y++)
            {
                for (var x = Math.Max(0, x0); x <= x1; x++)
                {
                    var l = Lum(x, y);
                    min = Math.Min(min, l);
                    max = Math.Max(max, l);
                }
            }

            // A lone punctuation mark (·, ., ,) is only a few antialiased pixels at low DPI.
            var minContrast = t.Text.Length == 1 && !char.IsLetterOrDigit(t.Text[0]) ? 15 : 40;
            if (max - min < minContrast)
            {
                problems.Add($"token {t.Id} '{t.Text}' has no ink");
            }

            Cover(t.Box.X0 * w, t.Box.Y0 * h, t.Box.X1 * w, t.Box.Y1 * h, 2);
        }

        var size = layout.Pages[page - 1];
        var sx = w / size.Width;
        var sy = h / size.Height;
        foreach (var op in layout.Ops.Where(o => o.Page == page && o is not TextOp))
        {
            var (l, t, r, b) = OpGeometry.Bounds(op);
            Cover(l * sx, t * sy, r * sx, b * sy, 2);
        }

        long dark = 0,
            stray = 0;
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (Lum(x, y) < 160)
                {
                    dark++;
                    if (!covered[(y * w) + x])
                    {
                        stray++;
                    }
                }
            }
        }

        if (dark > 0 && (double)stray / dark > MaxStrayInk)
        {
            problems.Add($"{stray} of {dark} dark pixels lie outside all tokens and graphics");
        }

        return problems;
    }
}

using System.Globalization;
using MusicianTax.Schema;
using MusicianTax.Synthesis;
using SkiaSharp;

namespace MusicianTax.Degradation;

/// <summary>The sampled parameters of one scan simulation (all recorded in the dataset).</summary>
public sealed record DegradationParams
{
    public required SeverityTier Severity { get; init; }

    public double RotationDeg { get; init; }

    /// <summary>Corner offsets (normalized) for the perspective warp: x0,y0,x1,y1,x2,y2,x3,y3.</summary>
    public IReadOnlyList<double> Corners { get; init; } = [0, 0, 0, 0, 0, 0, 0, 0];

    public double ShiftX { get; init; }

    public double ShiftY { get; init; }

    public double Scale { get; init; } = 1;

    public double BlurSigmaPx { get; init; }

    public double MotionBlurPx { get; init; }

    /// <summary>Down- then up-sampling factor (1 = none).</summary>
    public double Resample { get; init; } = 1;

    public int JpegQuality { get; init; } = 100;

    public double NoiseSigma { get; init; }

    public double SaltPepper { get; init; }

    /// <summary>Darkest factor of the illumination gradient (1 = even light).</summary>
    public double Illumination { get; init; } = 1;

    public double ShadowStrength { get; init; }

    /// <summary>Contrast factor of the ink (1 = unchanged, lower = faded).</summary>
    public double Fade { get; init; } = 1;

    public double PaperTexture { get; init; }

    /// <summary>The operations as recorded in <see cref="DegradationRecord"/>.</summary>
    public IReadOnlyList<DegradationOp> ToOps()
    {
        static Dictionary<string, double> P(params (string, double)[] kv) =>
            kv.ToDictionary(k => k.Item1, k => Math.Round(k.Item2, 6), StringComparer.Ordinal);
        var ops = new List<DegradationOp>();
        if (RotationDeg != 0)
        {
            ops.Add(new DegradationOp("rotation", P(("degrees", RotationDeg))));
        }

        if (Corners.Any(c => c != 0))
        {
            ops.Add(
                new DegradationOp("perspective", P([.. Corners.Select((c, i) => ($"c{i}", c))]))
            );
        }

        if (ShiftX != 0 || ShiftY != 0 || Scale != 1)
        {
            ops.Add(
                new DegradationOp("crop_shift", P(("dx", ShiftX), ("dy", ShiftY), ("scale", Scale)))
            );
        }

        if (Resample < 1)
        {
            ops.Add(new DegradationOp("low_resolution", P(("factor", Resample))));
        }

        if (BlurSigmaPx > 0)
        {
            ops.Add(new DegradationOp("gaussian_blur", P(("sigma_px", BlurSigmaPx))));
        }

        if (MotionBlurPx > 0)
        {
            ops.Add(new DegradationOp("motion_blur", P(("length_px", MotionBlurPx))));
        }

        if (Fade < 1)
        {
            ops.Add(new DegradationOp("faded_text", P(("contrast", Fade))));
        }

        if (Illumination < 1)
        {
            ops.Add(new DegradationOp("illumination_gradient", P(("min_factor", Illumination))));
        }

        if (ShadowStrength > 0)
        {
            ops.Add(new DegradationOp("shadow", P(("strength", ShadowStrength))));
        }

        if (PaperTexture > 0)
        {
            ops.Add(new DegradationOp("paper_texture", P(("amplitude", PaperTexture))));
        }

        if (NoiseSigma > 0)
        {
            ops.Add(new DegradationOp("gaussian_noise", P(("sigma", NoiseSigma))));
        }

        if (SaltPepper > 0)
        {
            ops.Add(new DegradationOp("salt_pepper", P(("probability", SaltPepper))));
        }

        if (JpegQuality < 100)
        {
            ops.Add(new DegradationOp("jpeg", P(("quality", JpegQuality))));
        }

        return ops;
    }
}

/// <summary>
/// Simulates scans and photos of clean page images. All geometric operations compose into
/// one 3×3 homography in normalized page coordinates, which also transforms the
/// annotations. Visibility is derived analytically from the parameters, so that the labels
/// are identical on every platform (pixels may differ slightly between Skia builds).
/// </summary>
public static class Degrader
{
    /// <summary>Sample parameters for a severity tier.</summary>
    public static DegradationParams Sample(SeverityTier tier, Rng rng)
    {
        double Sym(double max) => rng.Uniform(-max, max);
        return tier switch
        {
            SeverityTier.None => new DegradationParams { Severity = tier },
            SeverityTier.Light => new DegradationParams
            {
                Severity = tier,
                RotationDeg = Math.Round(Sym(0.8), 3),
                BlurSigmaPx = Math.Round(rng.Uniform(0, 0.6), 3),
                JpegQuality = rng.Between(82, 95),
                NoiseSigma = Math.Round(rng.Uniform(1, 5), 2),
                Illumination = Math.Round(rng.Uniform(0.92, 1.0), 3),
                PaperTexture = Math.Round(rng.Uniform(0, 4), 2),
            },
            SeverityTier.Medium => new DegradationParams
            {
                Severity = tier,
                RotationDeg = Math.Round(Sym(2.0), 3),
                Corners = [.. Enumerable.Range(0, 8).Select(_ => Math.Round(Sym(0.012), 5))],
                BlurSigmaPx = Math.Round(rng.Uniform(0.5, 1.1), 3),
                Resample = rng.Chance(0.4) ? Math.Round(rng.Uniform(0.6, 0.8), 3) : 1,
                JpegQuality = rng.Between(55, 80),
                NoiseSigma = Math.Round(rng.Uniform(4, 10), 2),
                SaltPepper = rng.Chance(0.3) ? Math.Round(rng.Uniform(0.0005, 0.002), 5) : 0,
                Illumination = Math.Round(rng.Uniform(0.78, 0.95), 3),
                ShadowStrength = rng.Chance(0.3) ? Math.Round(rng.Uniform(0.1, 0.3), 3) : 0,
                Fade = rng.Chance(0.3) ? Math.Round(rng.Uniform(0.65, 0.9), 3) : 1,
                PaperTexture = Math.Round(rng.Uniform(3, 8), 2),
            },
            _ => new DegradationParams
            {
                Severity = tier,
                RotationDeg = Math.Round(Sym(5.0), 3),
                Corners = [.. Enumerable.Range(0, 8).Select(_ => Math.Round(Sym(0.035), 5))],
                ShiftX = Math.Round(Sym(0.04), 4),
                ShiftY = Math.Round(Sym(0.04), 4),
                Scale = Math.Round(rng.Uniform(0.96, 1.06), 4),
                BlurSigmaPx = Math.Round(rng.Uniform(0.8, 1.6), 3),
                MotionBlurPx = rng.Chance(0.3) ? Math.Round(rng.Uniform(2, 5), 2) : 0,
                Resample = rng.Chance(0.5) ? Math.Round(rng.Uniform(0.5, 0.75), 3) : 1,
                JpegQuality = rng.Between(25, 55),
                NoiseSigma = Math.Round(rng.Uniform(8, 20), 2),
                SaltPepper = rng.Chance(0.5) ? Math.Round(rng.Uniform(0.001, 0.006), 5) : 0,
                Illumination = Math.Round(rng.Uniform(0.6, 0.85), 3),
                ShadowStrength = rng.Chance(0.5) ? Math.Round(rng.Uniform(0.2, 0.5), 3) : 0,
                Fade = rng.Chance(0.5) ? Math.Round(rng.Uniform(0.5, 0.8), 3) : 1,
                PaperTexture = Math.Round(rng.Uniform(5, 14), 2),
            },
        };
    }

    /// <summary>The homography (normalized page coordinates) of the geometric operations.</summary>
    public static Homography Geometry(DegradationParams p, double aspect)
    {
        var h = Homography.Identity;
        if (p.Scale != 1 || p.ShiftX != 0 || p.ShiftY != 0)
        {
            h = Homography
                .Translation(0.5 + p.ShiftX, 0.5 + p.ShiftY)
                .After(Homography.Scale(p.Scale, p.Scale))
                .After(Homography.Translation(-0.5, -0.5));
        }

        if (p.RotationDeg != 0)
        {
            h = Homography.Rotation(p.RotationDeg * Math.PI / 180, 0.5, 0.5, aspect).After(h);
        }

        if (p.Corners.Any(c => c != 0))
        {
            Point2[] src = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
            var c = p.Corners;
            Point2[] dst =
            [
                new(c[0], c[1]),
                new(1 + c[2], c[3]),
                new(1 + c[4], 1 + c[5]),
                new(c[6], 1 + c[7]),
            ];
            h = Homography.FromPoints(src, dst).After(h);
        }

        return h.Rounded();
    }

    /// <summary>Apply the degradation to a clean page image.</summary>
    public static SKBitmap Apply(SKBitmap clean, DegradationParams p, Homography h, Rng rng)
    {
        var w = clean.Width;
        var hgt = clean.Height;
        var paper = new SKColor(250, 248, 242);
        var current = new SKBitmap(
            new SKImageInfo(w, hgt, SKColorType.Rgba8888, SKAlphaType.Premul)
        );
        using (var canvas = new SKCanvas(current))
        {
            canvas.Clear(p.Severity == SeverityTier.None ? SKColors.White : paper);
            // Pixel matrix = S · H · S⁻¹ with S = diag(w, h).
            var m = h.M;
            var matrix = new SKMatrix(
                (float)m[0],
                (float)(m[1] * w / hgt),
                (float)(m[2] * w),
                (float)(m[3] * hgt / w),
                (float)m[4],
                (float)(m[5] * hgt),
                (float)(m[6] / w),
                (float)(m[7] / hgt),
                (float)m[8]
            );
            canvas.SetMatrix(matrix);
            using var image = SKImage.FromBitmap(clean);
            using var paint = new SKPaint { BlendMode = SKBlendMode.Multiply };
            canvas.DrawImage(
                image,
                0,
                0,
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None),
                paint
            );
        }

        if (p.Severity == SeverityTier.None)
        {
            return current;
        }

        if (p.Resample < 1)
        {
            var sw = Math.Max(1, (int)(w * p.Resample));
            var sh = Math.Max(1, (int)(hgt * p.Resample));
            using var small = current.Resize(
                new SKImageInfo(sw, sh, SKColorType.Rgba8888, SKAlphaType.Premul),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None)
            );
            var up = small.Resize(
                new SKImageInfo(w, hgt, SKColorType.Rgba8888, SKAlphaType.Premul),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None)
            );
            current.Dispose();
            current = up;
        }

        if (p.BlurSigmaPx > 0 || p.MotionBlurPx > 0)
        {
            var blurred = new SKBitmap(current.Info);
            using (var canvas = new SKCanvas(blurred))
            {
                canvas.Clear(paper);
                using var filter =
                    p.MotionBlurPx > 0
                        ? SKImageFilter.CreateBlur(
                            (float)(p.MotionBlurPx / 2),
                            (float)Math.Max(0.01, p.BlurSigmaPx / 3)
                        )
                        : SKImageFilter.CreateBlur((float)p.BlurSigmaPx, (float)p.BlurSigmaPx);
                using var paint = new SKPaint { ImageFilter = filter };
                canvas.DrawBitmap(current, 0, 0, paint);
            }

            current.Dispose();
            current = blurred;
        }

        PixelOps(current, p, rng);

        if (p.JpegQuality < 100)
        {
            using var data = current.Encode(SKEncodedImageFormat.Jpeg, p.JpegQuality);
            var decoded = SKBitmap.Decode(data);
            var converted = new SKBitmap(
                new SKImageInfo(w, hgt, SKColorType.Rgba8888, SKAlphaType.Premul)
            );
            using (var canvas = new SKCanvas(converted))
            {
                canvas.DrawBitmap(decoded, 0, 0);
            }

            decoded.Dispose();
            current.Dispose();
            current = converted;
        }

        return current;
    }

    private static void PixelOps(SKBitmap bmp, DegradationParams p, Rng rng)
    {
        var w = bmp.Width;
        var h = bmp.Height;
        var span = bmp.GetPixelSpan();
        var bytes = span.ToArray();
        // Low-frequency paper texture: a coarse grid of random offsets, bilinearly interpolated.
        const int cell = 48;
        var gw = (w / cell) + 2;
        var gh = (h / cell) + 2;
        var grid = new double[gw * gh];
        for (var i = 0; i < grid.Length; i++)
        {
            grid[i] = (rng.NextDouble() - 0.5) * 2 * p.PaperTexture;
        }

        var shadowEdge = rng.NextInt(4);
        var shadowWidth = rng.Uniform(0.05, 0.15);
        var gradAngle = rng.NextInt(4);
        for (var y = 0; y < h; y++)
        {
            var gy = (double)y / cell;
            var iy = (int)gy;
            var fy = gy - iy;
            var ny = (double)y / h;
            for (var x = 0; x < w; x++)
            {
                var o = ((y * w) + x) * 4;
                var nx = (double)x / w;
                var gx = (double)x / cell;
                var ix = (int)gx;
                var fx = gx - ix;
                var tex =
                    (grid[(iy * gw) + ix] * (1 - fx) * (1 - fy))
                    + (grid[(iy * gw) + ix + 1] * fx * (1 - fy))
                    + (grid[((iy + 1) * gw) + ix] * (1 - fx) * fy)
                    + (grid[((iy + 1) * gw) + ix + 1] * fx * fy);
                var t = gradAngle switch
                {
                    0 => nx,
                    1 => 1 - nx,
                    2 => ny,
                    _ => 1 - ny,
                };
                var light = 1 - ((1 - p.Illumination) * t);
                if (p.ShadowStrength > 0)
                {
                    var d = shadowEdge switch
                    {
                        0 => nx,
                        1 => 1 - nx,
                        2 => ny,
                        _ => 1 - ny,
                    };
                    if (d < shadowWidth)
                    {
                        light *= 1 - (p.ShadowStrength * (1 - (d / shadowWidth)));
                    }
                }

                var noise =
                    p.NoiseSigma > 0
                        ? (rng.NextDouble() + rng.NextDouble() + rng.NextDouble() - 1.5)
                            * 2
                            * p.NoiseSigma
                        : 0;
                var salt =
                    p.SaltPepper > 0 && rng.NextDouble() < p.SaltPepper
                        ? (rng.Chance(0.5) ? 255.0 : -255.0)
                        : 0;
                for (var ch = 0; ch < 3; ch++)
                {
                    double v = bytes[o + ch];
                    v = 255 - ((255 - v) * p.Fade);
                    v = (v * light) + tex + noise + salt;
                    bytes[o + ch] = (byte)Math.Clamp(Math.Round(v), 0, 255);
                }
            }
        }

        bytes.CopyTo(bmp.GetPixelSpan());
        bmp.NotifyPixelsChanged();
    }

    /// <summary>
    /// The visibility of a token after degradation: clipping from the transformed geometry,
    /// legibility from the parameters (text height in pixels, blur, contrast and noise).
    /// </summary>
    public static Visibility TokenVisibility(
        BBox cleanBox,
        Quad transformed,
        double pageHeightPx,
        DegradationParams p
    )
    {
        var bounds = transformed.Bounds();
        var area = bounds.Area;
        var visible =
            area <= 0
                ? 0
                : (
                    bounds.Intersect(new BBox(0, 0, 1, 1)) is var i && i.X1 > i.X0 && i.Y1 > i.Y0
                        ? i.Area / area
                        : 0
                );
        if (visible < 0.5)
        {
            return Visibility.Clipped;
        }

        var heightPx = cleanBox.Height * pageHeightPx * p.Scale * p.Resample;
        var blur = p.BlurSigmaPx + (p.MotionBlurPx / 2);
        var contrast = p.Fade * p.Illumination * (1 - p.ShadowStrength);
        // An empirical score: effective text height in pixels, reduced by blur, low contrast,
        // strong JPEG compression and noise. Tuned so that the severe tier leaves a fifth to a
        // third of the tokens illegible (see the dataset report).
        var legibility =
            (heightPx / (1 + (0.8 * blur))) * Math.Sqrt(contrast) * (p.JpegQuality < 40 ? 0.85 : 1)
            - (p.NoiseSigma / 25);
        if (legibility < 3.0)
        {
            return Visibility.Degraded;
        }

        return visible < 0.98 ? Visibility.PartiallyClipped : Visibility.Visible;
    }

    /// <summary>A short, invariant description of the parameters (for reports).</summary>
    public static string Describe(DegradationParams p) =>
        string.Join(
            ", ",
            p.ToOps()
                .Select(o =>
                    o.Name
                    + "("
                    + string.Join(
                        " ",
                        o.Parameters.Select(kv =>
                            kv.Key + "=" + kv.Value.ToString("G4", CultureInfo.InvariantCulture)
                        )
                    )
                    + ")"
                )
        );
}

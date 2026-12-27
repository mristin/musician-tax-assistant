using System.Globalization;
using System.Text;
using Microsoft.ML.OnnxRuntime;
using MusicianTax.Ingestion.Pdf;
using MusicianTax.Schema;
using SkiaSharp;

namespace MusicianTax.Ingestion.Ocr;

/// <summary>Settings of the PaddleOCR pipeline (DESIGN.md §7.3.6).</summary>
public sealed record PaddleOcrSettings
{
    /// <summary>The long side of the detector input is at most this (pixels; native size below).</summary>
    public int DetMaxSide { get; init; } = 4000;

    /// <summary>Probability threshold of the text map.</summary>
    public double BinaryThreshold { get; init; } = 0.3;

    /// <summary>Minimum mean probability inside a box.</summary>
    public double BoxThreshold { get; init; } = 0.6;

    /// <summary>Boxes are grown by <c>area × ratio / perimeter</c>.</summary>
    public double UnclipRatio { get; init; } = 1.5;

    /// <summary>Lines whose recognition confidence is below this are dropped.</summary>
    public double DropScore { get; init; } = 0.5;

    /// <summary>Share of the line height kept for word boxes (centred), to match glyph boxes.</summary>
    public double WordHeightFactor { get; init; } = 1.0;

    public int RecBatchSize { get; init; } = 8;

    /// <summary>A short string of the settings for the engine name.</summary>
    internal string Describe() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"det{DetMaxSide}-t{BinaryThreshold}-b{BoxThreshold}-u{UnclipRatio}-d{DropScore}-h{WordHeightFactor}"
        );
}

/// <summary>
/// PaddleOCR (PP-OCR detection + recognition) through ONNX Runtime on the CPU, with the pre-
/// and post-processing written in C#: DB post-processing for detection, greedy CTC decoding
/// for recognition, and word boxes from the time steps of the characters. Sessions use one
/// thread each, so results do not depend on the machine's core count; the engine is safe to
/// use from several threads (pages in parallel).
/// </summary>
public sealed class PaddleOcrEngine : IOcrEngine, IDisposable
{
    private readonly InferenceSession _det;
    private readonly InferenceSession _rec;
    private readonly string _detInput;
    private readonly string _recInput;
    private readonly string[] _dict;
    private readonly int _recHeight;
    private readonly PaddleOcrSettings _settings;

    private PaddleOcrEngine(
        string name,
        InferenceSession det,
        InferenceSession rec,
        string[] dict,
        int recHeight,
        PaddleOcrSettings settings
    )
    {
        Name = name;
        _det = det;
        _rec = rec;
        _detInput = det.InputNames[0];
        _recInput = rec.InputNames[0];
        _dict = dict;
        _recHeight = recHeight;
        _settings = settings;
    }

    public string Name { get; }

    /// <summary>
    /// Load a model directory with <c>det.onnx</c>, <c>rec.onnx</c> and <c>dict.txt</c>
    /// (one character per line).
    /// </summary>
    public static PaddleOcrEngine Load(string modelDir, PaddleOcrSettings? settings = null)
    {
        settings ??= new PaddleOcrSettings();
        foreach (var f in new[] { "det.onnx", "rec.onnx", "dict.txt" })
        {
            if (!File.Exists(Path.Combine(modelDir, f)))
            {
                throw new IngestionException(
                    $"The OCR model file {f} is missing in {modelDir} (run python3 dev/fetch_models.py)."
                );
            }

            if (
                f.EndsWith(".onnx", StringComparison.Ordinal)
                && IsLfsPointer(Path.Combine(modelDir, f))
            )
            {
                throw new IngestionException(
                    $"{Path.Combine(modelDir, f)} is a Git LFS pointer: run git lfs install && git lfs pull."
                );
            }
        }

        using var options = new SessionOptions
        {
            IntraOpNumThreads = 1,
            InterOpNumThreads = 1,
            ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            LogSeverityLevel = OrtLoggingLevel.ORT_LOGGING_LEVEL_ERROR,
            // Input shapes change with every page and line batch: no planning by shape.
            EnableMemoryPattern = false,
        };
        var det = new InferenceSession(Path.Combine(modelDir, "det.onnx"), options);
        var rec = new InferenceSession(Path.Combine(modelDir, "rec.onnx"), options);
        var dict = File.ReadAllText(Path.Combine(modelDir, "dict.txt"), Encoding.UTF8)
            .Replace("\r", "", StringComparison.Ordinal)
            .Split('\n');
        if (dict.Length > 0 && dict[^1].Length == 0)
        {
            dict = dict[..^1];
        }

        var dims = rec.InputMetadata[rec.InputNames[0]].Dimensions;
        var height = dims.Length == 4 && dims[2] > 0 ? dims[2] : 48;
        // The output has one class per character, the CTC blank first and a space last.
        var classes = rec.OutputMetadata[rec.OutputNames[0]].Dimensions[^1];
        var full = classes == dict.Length + 2 ? [.. dict, " "] : dict;
        var name =
            $"{Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(modelDir)))}/{settings.Describe()}";
        return new PaddleOcrEngine(name, det, rec, full, height, settings);
    }

    private static bool IsLfsPointer(string path)
    {
        using var s = File.OpenRead(path);
        var head = new byte[40];
        var n = s.Read(head, 0, head.Length);
        return Encoding
            .ASCII.GetString(head, 0, n)
            .StartsWith("version https://git-lfs", StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _det.Dispose();
        _rec.Dispose();
    }

    public IReadOnlyList<OcrWord> Recognize(RenderedPage page, CancellationToken cancellationToken)
    {
        var boxes = Detect(page);
        cancellationToken.ThrowIfCancellationRequested();
        var words = new List<OcrWord>();
        var order = Enumerable
            .Range(0, boxes.Count)
            .OrderBy(i => boxes[i].Width / Math.Max(boxes[i].Height, 1))
            .ToList();
        for (var start = 0; start < order.Count; start += _settings.RecBatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = order
                .Skip(start)
                .Take(_settings.RecBatchSize)
                .Select(i => boxes[i])
                .ToList();
            words.AddRange(RecognizeBatch(page, batch));
        }

        // Top to bottom, then left to right (layout reorders anyway; this keeps output stable).
        return
        [
            .. words
                .OrderBy(w => Math.Round((w.P0.Y + w.P3.Y) / 2))
                .ThenBy(w => w.P0.X)
                .ThenBy(w => w.Text, StringComparer.Ordinal),
        ];
    }

    // ---------------------------------------------------------------- detection

    private static readonly float[] DetMean = [0.485f, 0.456f, 0.406f];
    private static readonly float[] DetStd = [0.229f, 0.224f, 0.225f];

    /// <summary>Text line boxes in page pixels.</summary>
    internal List<RotatedRect> Detect(RenderedPage page)
    {
        var scale = Math.Min(1.0, (double)_settings.DetMaxSide / Math.Max(page.Width, page.Height));
        var w = Math.Max(32, (int)Math.Round(page.Width * scale / 32) * 32);
        var h = Math.Max(32, (int)Math.Round(page.Height * scale / 32) * 32);
        var pixels = Resize(page, w, h);
        var input = new float[3 * w * h];
        var plane = w * h;
        for (var i = 0; i < plane; i++)
        {
            // BGR order, as PaddleOCR reads images with OpenCV.
            for (var c = 0; c < 3; c++)
            {
                input[(c * plane) + i] = ((pixels[(i * 4) + c] / 255f) - DetMean[c]) / DetStd[c];
            }
        }

        float[] prob;
        int mw,
            mh;
        using (var runOptions = new RunOptions())
        using (var tensor = OrtValue.CreateTensorValueFromMemory(input, [1, 3, h, w]))
        using (var outputs = _det.Run(runOptions, [_detInput], [tensor], _det.OutputNames))
        {
            var shape = outputs[0].GetTensorTypeAndShape().Shape;
            mh = (int)shape[^2];
            mw = (int)shape[^1];
            prob = outputs[0].GetTensorDataAsSpan<float>().ToArray();
        }

        var sx = (double)page.Width / mw;
        var sy = (double)page.Height / mh;
        var result = new List<RotatedRect>();
        foreach (var rect in DbPostProcess(prob, mw, mh))
        {
            // To page pixels; the axis stays (scales are almost equal), sizes scale.
            var r = new RotatedRect(
                rect.Cx * sx,
                rect.Cy * sy,
                rect.Width * sx,
                rect.Height * sy,
                rect.Angle
            );
            if (Math.Min(r.Width, r.Height) >= 3)
            {
                result.Add(r);
            }
        }

        return result;
    }

    /// <summary>
    /// Differentiable-binarization post-processing: threshold, connected components,
    /// minimum-area rectangle, box score, unclip.
    /// </summary>
    internal List<RotatedRect> DbPostProcess(float[] prob, int w, int h)
    {
        var t = (float)_settings.BinaryThreshold;
        var label = new int[w * h];
        var boxes = new List<RotatedRect>();
        var stack = new Stack<int>();
        var next = 0;
        for (var start = 0; start < prob.Length; start++)
        {
            if (prob[start] <= t || label[start] != 0)
            {
                continue;
            }

            next++;
            // Extreme pixels per row are enough for the convex hull.
            var rows = new Dictionary<int, (int Min, int Max)>();
            var count = 0;
            label[start] = next;
            stack.Push(start);
            while (stack.Count > 0)
            {
                var p = stack.Pop();
                count++;
                var (x, y) = (p % w, p / w);
                rows[y] = rows.TryGetValue(y, out var r)
                    ? (Math.Min(r.Min, x), Math.Max(r.Max, x))
                    : (x, x);
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        var (nx, ny) = (x + dx, y + dy);
                        if ((dx | dy) == 0 || nx < 0 || ny < 0 || nx >= w || ny >= h)
                        {
                            continue;
                        }

                        var q = (ny * w) + nx;
                        if (label[q] == 0 && prob[q] > t)
                        {
                            label[q] = next;
                            stack.Push(q);
                        }
                    }
                }
            }

            if (count < 4 || boxes.Count >= 3000)
            {
                continue;
            }

            var hull = OcrGeometry.ConvexHull(
                rows.SelectMany(kv =>
                    new[] { new Point2(kv.Value.Min, kv.Key), new Point2(kv.Value.Max, kv.Key) }
                )
            );
            var rect = OcrGeometry.MinAreaRect(hull);
            if (Math.Min(rect.Width, rect.Height) < 3)
            {
                continue;
            }

            if (Score(prob, w, h, rect) < _settings.BoxThreshold)
            {
                continue;
            }

            var area = rect.Width * rect.Height;
            var perimeter = 2 * (rect.Width + rect.Height);
            var grown = rect.Grow(area * _settings.UnclipRatio / perimeter);
            if (Math.Min(grown.Width, grown.Height) < 5)
            {
                continue;
            }

            boxes.Add(grown);
        }

        return boxes;
    }

    /// <summary>The mean probability inside the rectangle.</summary>
    private static double Score(float[] prob, int w, int h, RotatedRect rect)
    {
        var c = rect.Corners();
        var x0 = Math.Max(0, (int)Math.Floor(c.Min(p => p.X)));
        var x1 = Math.Min(w - 1, (int)Math.Ceiling(c.Max(p => p.X)));
        var y0 = Math.Max(0, (int)Math.Floor(c.Min(p => p.Y)));
        var y1 = Math.Min(h - 1, (int)Math.Ceiling(c.Max(p => p.Y)));
        var inside = rect.Grow(0.5);
        double sum = 0;
        var n = 0;
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                if (inside.Contains(x, y))
                {
                    sum += prob[(y * w) + x];
                    n++;
                }
            }
        }

        return n == 0 ? 0 : sum / n;
    }

    private static byte[] Resize(RenderedPage page, int w, int h)
    {
        if (w == page.Width && h == page.Height)
        {
            return page.Bgra;
        }

        var info = new SKImageInfo(
            page.Width,
            page.Height,
            SKColorType.Bgra8888,
            SKAlphaType.Premul
        );
        using var src = new SKBitmap(info);
        page.Bgra.AsSpan().CopyTo(src.GetPixelSpan());
        using var dst = src.Resize(
            new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear)
        );
        return dst.GetPixelSpan().ToArray();
    }

    // -------------------------------------------------------------- recognition

    private sealed record Strip(RotatedRect Rect, Point2[] Corners, int Width);

    private List<OcrWord> RecognizeBatch(RenderedPage page, List<RotatedRect> rects)
    {
        var strips = rects.Select(r => MakeStrip(r)).ToList();
        var width = Math.Max(320, strips.Max(s => s.Width));
        var hgt = _recHeight;
        var plane = width * hgt;
        var input = new float[strips.Count * 3 * plane];
        for (var b = 0; b < strips.Count; b++)
        {
            Sample(page, strips[b], input.AsSpan(b * 3 * plane, 3 * plane), width, hgt);
        }

        using var runOptions = new RunOptions();
        using var tensor = OrtValue.CreateTensorValueFromMemory(
            input,
            [strips.Count, 3, hgt, width]
        );
        using var outputs = _rec.Run(runOptions, [_recInput], [tensor], _rec.OutputNames);
        var shape = outputs[0].GetTensorTypeAndShape().Shape;
        var (steps, classes) = ((int)shape[1], (int)shape[2]);
        var probs = outputs[0].GetTensorDataAsSpan<float>();
        var words = new List<OcrWord>();
        for (var b = 0; b < strips.Count; b++)
        {
            var chars = Decode(probs.Slice(b * steps * classes, steps * classes), steps, classes);
            words.AddRange(ToWords(strips[b], chars, (double)width / steps));
        }

        return words;
    }

    /// <summary>The corners of the text in reading direction and the strip width at the model's height.</summary>
    private Strip MakeStrip(RotatedRect r)
    {
        var c = r.Corners();
        // Vertical text (much taller than wide): turn it so it reads along the strip.
        if (r.Height >= 1.5 * r.Width)
        {
            c = [c[1], c[2], c[3], c[0]];
        }

        var w = Dist(c[0], c[1]);
        var h = Math.Max(Dist(c[0], c[3]), 1);
        var sw = (int)Math.Clamp(Math.Ceiling(_recHeight * w / h), 1, 4000);
        return new Strip(r, c, sw);
    }

    /// <summary>Bilinear sampling of the rectangle into a normalized strip, padded with zeros.</summary>
    private static void Sample(RenderedPage page, Strip s, Span<float> dst, int width, int height)
    {
        var plane = width * height;
        var (p0, p1, p3) = (s.Corners[0], s.Corners[1], s.Corners[3]);
        var (ux, uy) = ((p1.X - p0.X) / s.Width, (p1.Y - p0.Y) / s.Width);
        var (vx, vy) = ((p3.X - p0.X) / height, (p3.Y - p0.Y) / height);
        var px = page.Bgra;
        var (pw, ph) = (page.Width, page.Height);
        Span<double> corner = stackalloc double[12];
        for (var v = 0; v < height; v++)
        {
            for (var u = 0; u < s.Width; u++)
            {
                var x = p0.X + ((u + 0.5) * ux) + ((v + 0.5) * vx) - 0.5;
                var y = p0.Y + ((u + 0.5) * uy) + ((v + 0.5) * vy) - 0.5;
                var x0 = (int)Math.Floor(x);
                var y0 = (int)Math.Floor(y);
                var (fx, fy) = (x - x0, y - y0);
                for (var k = 0; k < 4; k++)
                {
                    var xx = x0 + (k & 1);
                    var yy = y0 + (k >> 1);
                    if (xx < 0 || yy < 0 || xx >= pw || yy >= ph)
                    {
                        corner[(k * 3) + 0] = corner[(k * 3) + 1] = corner[(k * 3) + 2] = 255;
                    }
                    else
                    {
                        var o = ((yy * pw) + xx) * 4;
                        corner[(k * 3) + 0] = px[o];
                        corner[(k * 3) + 1] = px[o + 1];
                        corner[(k * 3) + 2] = px[o + 2];
                    }
                }

                var (w00, w10, w01, w11) = (
                    (1 - fx) * (1 - fy),
                    fx * (1 - fy),
                    (1 - fx) * fy,
                    fx * fy
                );
                var at = (v * width) + u;
                for (var c = 0; c < 3; c++)
                {
                    var value =
                        (corner[c] * w00)
                        + (corner[3 + c] * w10)
                        + (corner[6 + c] * w01)
                        + (corner[9 + c] * w11);
                    dst[(c * plane) + at] = (float)((value / 127.5) - 1);
                }
            }
        }
    }

    /// <summary>A decoded character: its text, time step and probability.</summary>
    private readonly record struct DecodedChar(string Text, int Step, float Prob);

    /// <summary>Greedy CTC decoding: arg max per step, repeats collapsed, blanks (class 0) removed.</summary>
    private List<DecodedChar> Decode(ReadOnlySpan<float> probs, int steps, int classes)
    {
        var result = new List<DecodedChar>();
        var previous = -1;
        for (var t = 0; t < steps; t++)
        {
            var row = probs.Slice(t * classes, classes);
            var best = 0;
            for (var k = 1; k < classes; k++)
            {
                if (row[k] > row[best])
                {
                    best = k;
                }
            }

            if (best != 0 && best != previous && best - 1 < _dict.Length)
            {
                result.Add(new DecodedChar(_dict[best - 1], t, row[best]));
            }

            previous = best;
        }

        return result;
    }

    /// <summary>Split a decoded line into words and place every word on the page.</summary>
    private List<OcrWord> ToWords(Strip strip, List<DecodedChar> chars, double stepWidth)
    {
        var words = new List<OcrWord>();
        if (chars.Count == 0 || chars.Average(c => c.Prob) < _settings.DropScore)
        {
            return words;
        }

        // Typical distance between neighbouring characters, for the margins of words.
        var gaps = new List<double>();
        for (var i = 1; i < chars.Count; i++)
        {
            if (
                !string.IsNullOrWhiteSpace(chars[i].Text)
                && !string.IsNullOrWhiteSpace(chars[i - 1].Text)
            )
            {
                gaps.Add((chars[i].Step - chars[i - 1].Step) * stepWidth);
            }
        }

        gaps.Sort();
        var pitch = gaps.Count > 0 ? gaps[gaps.Count / 2] : _recHeight * 0.5;
        var c = strip.Corners;
        var (p0, p1, p2, p3) = (c[0], c[1], c[2], c[3]);
        var keep = Math.Clamp(_settings.WordHeightFactor, 0.1, 1.0);
        var inset = (1 - keep) / 2;
        Point2 Lerp(Point2 a, Point2 b, double f) =>
            new(a.X + ((b.X - a.X) * f), a.Y + ((b.Y - a.Y) * f));
        var top0 = Lerp(p0, p3, inset);
        var top1 = Lerp(p1, p2, inset);
        var bottom0 = Lerp(p0, p3, 1 - inset);
        var bottom1 = Lerp(p1, p2, 1 - inset);

        var start = 0;
        while (start < chars.Count)
        {
            if (string.IsNullOrWhiteSpace(chars[start].Text))
            {
                start++;
                continue;
            }

            var end = start;
            while (end + 1 < chars.Count && !string.IsNullOrWhiteSpace(chars[end + 1].Text))
            {
                end++;
            }

            var text = string.Concat(chars.Skip(start).Take(end - start + 1).Select(ch => ch.Text));
            var x0 = Math.Max(0, ((chars[start].Step + 0.5) * stepWidth) - (pitch / 2));
            var x1 = Math.Min(strip.Width, ((chars[end].Step + 0.5) * stepWidth) + (pitch / 2));
            var f0 = x0 / strip.Width;
            var f1 = Math.Max(x1, x0 + 1) / strip.Width;
            var prob = chars.Skip(start).Take(end - start + 1).Average(ch => ch.Prob);
            words.Add(
                new OcrWord(
                    text.Normalize(NormalizationForm.FormC),
                    Lerp(top0, top1, f0),
                    Lerp(top0, top1, Math.Min(f1, 1)),
                    Lerp(bottom0, bottom1, Math.Min(f1, 1)),
                    Lerp(bottom0, bottom1, f0),
                    Math.Round(prob, 4)
                )
            );
            start = end + 1;
        }

        return words;
    }

    private static double Dist(Point2 a, Point2 b) =>
        Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)));
}

using MusicianTax.Schema;

namespace MusicianTax.Ingestion.Layout;

/// <summary>
/// A positioned piece of text before layout: a glyph of a text layer, or a word found by
/// OCR. Coordinates are in display space of the page (points, origin bottom-left, y up).
/// </summary>
/// <param name="Value">The text (a letter for text layers, a whole word for OCR).</param>
/// <param name="StartX">Start of the baseline.</param>
/// <param name="StartY">Start of the baseline.</param>
/// <param name="EndX">End of the baseline (start plus the advance).</param>
/// <param name="EndY">End of the baseline.</param>
/// <param name="Size">Font size or, for OCR, text height in points.</param>
/// <param name="Box">The box of the element in normalized page coordinates.</param>
/// <param name="Quad">The rotated box, if the element is not upright.</param>
/// <param name="Font">The font (text layers only).</param>
/// <param name="Confidence">1 for text layers.</param>
/// <param name="IsWord">Whether the element is already a whole word (OCR): it is never joined with neighbours.</param>
internal sealed record Glyph(
    string Value,
    double StartX,
    double StartY,
    double EndX,
    double EndY,
    double Size,
    BBox Box,
    Quad? Quad,
    FontInfo? Font,
    double Confidence,
    bool IsWord
);

/// <summary>A word after layout, before IDs are assigned.</summary>
internal sealed record LaidWord(
    string Text,
    BBox Box,
    Quad? Quad,
    FontInfo? Font,
    double Confidence
);

/// <summary>A line after layout.</summary>
internal sealed record LaidLine(IReadOnlyList<LaidWord> Words, BBox Box, double AngleDegrees);

/// <summary>A block after layout.</summary>
internal sealed record LaidBlock(IReadOnlyList<LaidLine> Lines, BBox Box);

/// <summary>
/// Reconstructs words, lines, blocks and the reading order of a page from positioned
/// glyphs (DESIGN.md §7.3.3). The order of glyphs in the file is not trusted. Adapted from
/// hajde-ano's <c>PdfTextReader</c> (same author, MIT): orientation clusters, rows by
/// baseline, column splits at wide gaps, recursive XY-cut, and joining of row parts read
/// one after the other.
/// </summary>
internal static class TextLayout
{
    /// <summary>Gap along the baseline, relative to the font size, that separates words.</summary>
    internal const double WordGap = 0.18;

    /// <summary>Gap along the baseline, relative to the font size, that separates columns.</summary>
    internal const double ColumnGap = 2.5;

    /// <summary>Angles below this (degrees) count as upright: words get no quad.</summary>
    internal const double UprightDegrees = 0.5;

    /// <summary>Lay out the glyphs of one page.</summary>
    public static IReadOnlyList<LaidBlock> Lay(
        IReadOnlyList<Glyph> glyphs,
        double widthPt,
        double heightPt
    )
    {
        var lines = ReadLines(glyphs);
        var laid = lines.Select(l => ToLine(l, widthPt, heightPt)).ToList();
        var blocks = new List<LaidBlock>();
        var current = new List<LaidLine>();
        Line? previous = null;
        for (var i = 0; i < lines.Count; i++)
        {
            if (previous is not null && IsBlockBreak(previous, lines[i]))
            {
                blocks.Add(new LaidBlock(current, BBox.UnionAll(current.Select(c => c.Box))));
                current = [];
            }

            current.Add(laid[i]);
            previous = lines[i];
        }

        if (current.Count > 0)
        {
            blocks.Add(new LaidBlock(current, BBox.UnionAll(current.Select(c => c.Box))));
        }

        return blocks;
    }

    private static LaidLine ToLine(Line line, double widthPt, double heightPt)
    {
        var words = new List<LaidWord>();
        var current = new List<FrameGlyph>();
        void Flush()
        {
            if (current.Count > 0)
            {
                words.Add(ToWord(line, current, widthPt, heightPt));
                current = [];
            }
        }

        FrameGlyph? last = null;
        foreach (var g in line.Glyphs)
        {
            if (
                last is not null
                && (
                    g.Source.IsWord
                    || last.Source.IsWord
                    || g.X0 - last.X1 > WordGap * Math.Max(g.Size, last.Size)
                )
            )
            {
                Flush();
            }

            current.Add(g);
            last = g;
        }

        Flush();
        var degrees = line.Angle * 180 / Math.PI;
        return new LaidLine(
            words,
            BBox.UnionAll(words.Select(w => w.Box)).ClipToUnit().Rounded(),
            Math.Round(degrees, 3)
        );
    }

    private static LaidWord ToWord(
        Line line,
        List<FrameGlyph> glyphs,
        double widthPt,
        double heightPt
    )
    {
        var text = string.Concat(glyphs.Select(g => g.Source.Value));
        var box = BBox.UnionAll(glyphs.Select(g => g.Source.Box)).ClipToUnit().Rounded();
        Quad? quad = null;
        var degrees = Math.Abs(line.Angle * 180 / Math.PI);
        if (degrees > UprightDegrees)
        {
            if (glyphs.Count == 1 && glyphs[0].Source.Quad is { } q)
            {
                quad = q.Rounded();
            }
            else
            {
                // The rectangle of the glyphs in the frame of the line, mapped back to the page.
                var x0 = glyphs.Min(g => g.X0);
                var x1 = glyphs.Max(g => g.X1);
                var bottom = glyphs.Min(g => g.Y - (0.25 * g.Size));
                var top = glyphs.Max(g => g.Y + (0.85 * g.Size));
                var cos = Math.Cos(line.Angle);
                var sin = Math.Sin(line.Angle);
                Point2 P(double fx, double fy)
                {
                    var x = (fx * cos) - (fy * sin);
                    var y = (fx * sin) + (fy * cos);
                    return new Point2(x / widthPt, 1 - (y / heightPt));
                }

                // Top-left, top-right, bottom-right, bottom-left (as in annotations).
                quad = new Quad(P(x0, top), P(x1, top), P(x1, bottom), P(x0, bottom)).Rounded();
            }
        }

        var font = glyphs[0].Source.Font;
        var confidence = Math.Round(glyphs.Average(g => g.Source.Confidence), 4);
        return new LaidWord(text, box, quad, font, confidence);
    }

    /// <summary>A glyph in the upright frame of its orientation.</summary>
    private sealed record FrameGlyph(Glyph Source, double X0, double X1, double Y, double Size);

    /// <summary>A line in the upright frame of its orientation.</summary>
    private sealed class Line(double angle, List<FrameGlyph> glyphs, int row)
    {
        public double Angle { get; } = angle;

        /// <summary>The row (baseline) the line was cut from.</summary>
        public int Row { get; } = row;

        public List<FrameGlyph> Glyphs { get; } = glyphs;

        public double X0 => Glyphs[0].X0;

        public double X1 => Glyphs.Max(g => g.X1);

        /// <summary>Baseline (median of the glyphs).</summary>
        public double Y { get; } = Median(glyphs.Select(g => g.Y));

        public double Size { get; } = Median(glyphs.Select(g => g.Size));

        public double Bottom => Y - (0.3 * Size);

        public double Top => Y + (0.9 * Size);
    }

    private static bool IsBlockBreak(Line previous, Line line)
    {
        if (Math.Abs(previous.Angle - line.Angle) > 1e-6)
        {
            return true;
        }

        // A line that is not directly below the previous one, or does not overlap it
        // horizontally, starts a new block.
        var size = Math.Max(previous.Size, line.Size);
        var down = previous.Y - line.Y;
        var overlap = Math.Min(previous.X1, line.X1) - Math.Max(previous.X0, line.X0);
        return down < 0 || down > 1.9 * size || overlap <= 0;
    }

    /// <summary>Reconstruct the lines of a page, in reading order.</summary>
    private static List<Line> ReadLines(IReadOnlyList<Glyph> glyphs)
    {
        var result = new List<Line>();
        foreach (
            var (angle, group) in GroupByOrientation(glyphs).OrderByDescending(g => g.Glyphs.Count)
        )
        {
            var lines = BuildLines(group).Select(l => new Line(angle, l.Glyphs, l.Row)).ToList();
            result.AddRange(JoinRows(ReadingOrder(lines)));
        }

        return result;
    }

    /// <summary>
    /// Group the glyphs by the direction of their baseline and rotate every group into an
    /// upright frame (text running left to right, y up).
    /// </summary>
    private static List<(double Angle, List<FrameGlyph> Glyphs)> GroupByOrientation(
        IReadOnlyList<Glyph> glyphs
    )
    {
        var candidates = glyphs
            .Select(g => (Glyph: g, Angle: Math.Atan2(g.EndY - g.StartY, g.EndX - g.StartX)))
            .OrderBy(c => c.Angle)
            .ToList();

        // Consecutive angles (sorted) closer than 3° belong together, so slightly skewed
        // scanned lines stay in one group.
        var clusters = new List<List<(Glyph Glyph, double Angle)>>();
        foreach (var c in candidates)
        {
            if (clusters.Count > 0 && c.Angle - clusters[^1][^1].Angle < 3 * Math.PI / 180)
            {
                clusters[^1].Add(c);
            }
            else
            {
                clusters.Add([c]);
            }
        }

        // The angles wrap around at ±180°.
        if (
            clusters.Count > 1
            && clusters[0][0].Angle + (2 * Math.PI) - clusters[^1][^1].Angle < 3 * Math.PI / 180
        )
        {
            clusters[0].AddRange(clusters[^1]);
            clusters.RemoveAt(clusters.Count - 1);
        }

        var groups = new List<(double, List<FrameGlyph>)>();
        foreach (var cluster in clusters)
        {
            var angle = Math.Atan2(
                cluster.Sum(c => Math.Sin(c.Angle)),
                cluster.Sum(c => Math.Cos(c.Angle))
            );
            // Snap almost-upright groups to exactly upright, so the output does not depend
            // on rounding noise of the glyph positions.
            if (Math.Abs(angle) < 1e-9)
            {
                angle = 0;
            }

            var cos = Math.Cos(angle);
            var sin = Math.Sin(angle);
            var frame = new List<FrameGlyph>(cluster.Count);
            foreach (var (g, _) in cluster)
            {
                var x0 = (g.StartX * cos) + (g.StartY * sin);
                var y = (-g.StartX * sin) + (g.StartY * cos);
                var advance = Math.Sqrt(
                    ((g.EndX - g.StartX) * (g.EndX - g.StartX))
                        + ((g.EndY - g.StartY) * (g.EndY - g.StartY))
                );
                frame.Add(new FrameGlyph(g, x0, x0 + Math.Max(advance, 0.01), y, g.Size));
            }

            groups.Add((angle, frame));
        }

        return groups;
    }

    /// <summary>Glyphs on (about) the same baseline, while lines are built.</summary>
    private sealed class Row(double top)
    {
        private double _sumY;
        private double _sumSize;

        public double Top { get; } = top;

        public List<FrameGlyph> Glyphs { get; } = [];

        public double Y => _sumY / Glyphs.Count;

        public double Size => _sumSize / Glyphs.Count;

        public void Add(FrameGlyph g)
        {
            Glyphs.Add(g);
            _sumY += g.Y;
            _sumSize += g.Size;
        }
    }

    /// <summary>
    /// Build lines from glyphs: glyphs on the same baseline form a row; a row is split
    /// where a wide gap separates columns. Duplicated glyphs (simulated bold) are dropped.
    /// </summary>
    private static List<(List<FrameGlyph> Glyphs, int Row)> BuildLines(List<FrameGlyph> glyphs)
    {
        var rows = new List<Row>();
        foreach (var g in glyphs.OrderByDescending(g => g.Y).ThenBy(g => g.X0))
        {
            Row? best = null;
            var bestDistance = double.PositiveInfinity;
            for (var r = rows.Count - 1; r >= 0; r--)
            {
                var row = rows[r];
                if (row.Top - g.Y > 2 * Math.Max(row.Size, g.Size))
                {
                    break;
                }

                var distance = Math.Abs(row.Y - g.Y);
                if (distance <= 0.45 * Math.Min(row.Size, g.Size) && distance < bestDistance)
                {
                    best = row;
                    bestDistance = distance;
                }
            }

            if (best is null)
            {
                best = new Row(g.Y);
                rows.Add(best);
            }

            best.Add(g);
        }

        var lines = new List<(List<FrameGlyph>, int)>();
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var ordered = rows[rowIndex].Glyphs.OrderBy(g => g.X0).ThenBy(g => g.Y).ToList();
            var current = new List<FrameGlyph>();
            var reach = double.NegativeInfinity;
            foreach (var g in ordered)
            {
                if (current.Count > 0)
                {
                    var last = current[^1];
                    var size = Math.Max(last.Size, g.Size);
                    if (
                        g.Source.Value == last.Source.Value
                        && Math.Abs(g.X0 - last.X0) < 0.15 * size
                        && Math.Abs(g.Y - last.Y) < 0.15 * size
                    )
                    {
                        continue;
                    }

                    if (g.X0 - reach > ColumnGap * size)
                    {
                        lines.Add((current, rowIndex));
                        current = [];
                        reach = double.NegativeInfinity;
                    }
                }

                current.Add(g);
                reach = Math.Max(reach, g.X1);
            }

            if (current.Count > 0)
            {
                lines.Add((current, rowIndex));
            }
        }

        return lines;
    }

    /// <summary>
    /// Join parts of the same row that are read one right after the other (a label and
    /// its value), so that they form one line again.
    /// </summary>
    private static List<Line> JoinRows(List<Line> ordered)
    {
        var result = new List<Line>();
        foreach (var line in ordered)
        {
            if (result.Count > 0 && result[^1].Row == line.Row && line.X0 > result[^1].X1)
            {
                var previous = result[^1];
                result[^1] = new Line(
                    previous.Angle,
                    [.. previous.Glyphs, .. line.Glyphs],
                    line.Row
                );
            }
            else
            {
                result.Add(line);
            }
        }

        return result;
    }

    /// <summary>
    /// Order lines for reading by recursive XY-cut: split at the widest empty band, either
    /// horizontal (top part first) or vertical (left part first).
    /// </summary>
    private static List<Line> ReadingOrder(List<Line> lines)
    {
        var result = new List<Line>();
        Cut(lines, result, 0);
        return result;
    }

    private static void Cut(List<Line> lines, List<Line> result, int depth)
    {
        if (lines.Count <= 1 || depth > 64)
        {
            result.AddRange(lines.OrderByDescending(l => l.Y).ThenBy(l => l.X0));
            return;
        }

        var (hGap, hAt) = WidestGap(lines.Select(l => (l.Bottom, l.Top)));
        var (vGap, vAt) = WidestGap(lines.Select(l => (l.X0, l.X1)));
        var size = Median(lines.Select(l => l.Size));

        // A vertical cut (columns) needs a real gutter; a horizontal cut any gap.
        if (vGap > 0.8 * size && vGap >= hGap)
        {
            Cut([.. lines.Where(l => l.X1 <= vAt)], result, depth + 1);
            Cut([.. lines.Where(l => l.X1 > vAt)], result, depth + 1);
        }
        else if (hGap > 0)
        {
            Cut([.. lines.Where(l => l.Bottom >= hAt)], result, depth + 1);
            Cut([.. lines.Where(l => l.Bottom < hAt)], result, depth + 1);
        }
        else
        {
            result.AddRange(lines.OrderByDescending(l => l.Y).ThenBy(l => l.X0));
        }
    }

    /// <summary>
    /// The widest gap between the projected intervals and a coordinate inside it (the lower
    /// end of the gap). (0, NaN) if the intervals cover one connected range.
    /// </summary>
    private static (double Width, double At) WidestGap(
        IEnumerable<(double Low, double High)> intervals
    )
    {
        var sorted = intervals.OrderBy(i => i.Low).ToList();
        var best = (Width: 0.0, At: double.NaN);
        var reach = sorted[0].High;
        foreach (var (low, high) in sorted.Skip(1))
        {
            if (low - reach > best.Width)
            {
                best = (low - reach, reach);
            }

            reach = Math.Max(reach, high);
        }

        return best;
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }
}

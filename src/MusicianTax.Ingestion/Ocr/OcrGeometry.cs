using MusicianTax.Schema;

namespace MusicianTax.Ingestion.Ocr;

/// <summary>A rotated rectangle: centre, axis along the text (|angle| ≤ 45°), width along it, height across.</summary>
internal readonly record struct RotatedRect(
    double Cx,
    double Cy,
    double Width,
    double Height,
    double Angle
)
{
    /// <summary>Corners top-left, top-right, bottom-right, bottom-left (image coordinates, y down).</summary>
    public Point2[] Corners()
    {
        var (ux, uy) = (Math.Cos(Angle), Math.Sin(Angle));
        var (vx, vy) = (-uy, ux);
        var (hw, hh) = (Width / 2, Height / 2);
        return
        [
            new(Cx - (hw * ux) - (hh * vx), Cy - (hw * uy) - (hh * vy)),
            new(Cx + (hw * ux) - (hh * vx), Cy + (hw * uy) - (hh * vy)),
            new(Cx + (hw * ux) + (hh * vx), Cy + (hw * uy) + (hh * vy)),
            new(Cx - (hw * ux) + (hh * vx), Cy - (hw * uy) + (hh * vy)),
        ];
    }

    /// <summary>The rectangle grown by <paramref name="d"/> on every side.</summary>
    public RotatedRect Grow(double d) =>
        this with
        {
            Width = Width + (2 * d),
            Height = Height + (2 * d),
        };

    /// <summary>Whether a point lies inside.</summary>
    public bool Contains(double x, double y)
    {
        var (dx, dy) = (x - Cx, y - Cy);
        var (ux, uy) = (Math.Cos(Angle), Math.Sin(Angle));
        var along = (dx * ux) + (dy * uy);
        var across = (-dx * uy) + (dy * ux);
        return Math.Abs(along) <= Width / 2 && Math.Abs(across) <= Height / 2;
    }
}

/// <summary>Geometry for the DB post-processing of text detection (no OpenCV).</summary>
internal static class OcrGeometry
{
    /// <summary>The convex hull (Andrew's monotone chain), counter-clockwise, without duplicates.</summary>
    public static List<Point2> ConvexHull(IEnumerable<Point2> points)
    {
        var p = points.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList();
        if (p.Count < 3)
        {
            return p;
        }

        static double Cross(Point2 o, Point2 a, Point2 b) =>
            ((a.X - o.X) * (b.Y - o.Y)) - ((a.Y - o.Y) * (b.X - o.X));

        var hull = new Point2[2 * p.Count];
        var k = 0;
        foreach (var q in p)
        {
            while (k >= 2 && Cross(hull[k - 2], hull[k - 1], q) <= 0)
            {
                k--;
            }

            hull[k++] = q;
        }

        for (int i = p.Count - 2, lower = k + 1; i >= 0; i--)
        {
            while (k >= lower && Cross(hull[k - 2], hull[k - 1], p[i]) <= 0)
            {
                k--;
            }

            hull[k++] = p[i];
        }

        return [.. hull.Take(k - 1)];
    }

    /// <summary>
    /// The minimum-area enclosing rectangle of a convex hull (rotating calipers over the hull
    /// edges). The returned axis is the side closest to horizontal.
    /// </summary>
    public static RotatedRect MinAreaRect(IReadOnlyList<Point2> hull)
    {
        if (hull.Count == 0)
        {
            return new RotatedRect(0, 0, 0, 0, 0);
        }

        if (hull.Count == 1)
        {
            return new RotatedRect(hull[0].X, hull[0].Y, 0, 0, 0);
        }

        var best = (Area: double.PositiveInfinity, Rect: default(RotatedRect));
        for (var i = 0; i < hull.Count; i++)
        {
            var a = hull[i];
            var b = hull[(i + 1) % hull.Count];
            var angle = Math.Atan2(b.Y - a.Y, b.X - a.X);
            var (ux, uy) = (Math.Cos(angle), Math.Sin(angle));
            double minU = double.PositiveInfinity,
                maxU = double.NegativeInfinity;
            double minV = double.PositiveInfinity,
                maxV = double.NegativeInfinity;
            foreach (var q in hull)
            {
                var u = (q.X * ux) + (q.Y * uy);
                var v = (-q.X * uy) + (q.Y * ux);
                minU = Math.Min(minU, u);
                maxU = Math.Max(maxU, u);
                minV = Math.Min(minV, v);
                maxV = Math.Max(maxV, v);
            }

            var area = (maxU - minU) * (maxV - minV);
            if (area < best.Area - 1e-9)
            {
                var cu = (minU + maxU) / 2;
                var cv = (minV + maxV) / 2;
                var cx = (cu * ux) - (cv * uy);
                var cy = (cu * uy) + (cv * ux);
                best = (area, Normalize(new RotatedRect(cx, cy, maxU - minU, maxV - minV, angle)));
            }
        }

        return best.Rect;
    }

    /// <summary>Turn the rectangle's axis into (-45°, 45°] by swapping width and height as needed.</summary>
    internal static RotatedRect Normalize(RotatedRect r)
    {
        var a = r.Angle;
        var (w, h) = (r.Width, r.Height);
        // Reduce to (-90°, 90°]: a rectangle is symmetric under 180°.
        while (a <= -Math.PI / 2)
        {
            a += Math.PI;
        }

        while (a > Math.PI / 2)
        {
            a -= Math.PI;
        }

        if (a > Math.PI / 4)
        {
            a -= Math.PI / 2;
            (w, h) = (h, w);
        }
        else if (a <= -Math.PI / 4)
        {
            a += Math.PI / 2;
            (w, h) = (h, w);
        }

        return new RotatedRect(r.Cx, r.Cy, w, h, a);
    }
}

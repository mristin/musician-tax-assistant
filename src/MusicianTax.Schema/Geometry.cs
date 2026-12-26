using System.Text.Json.Serialization;

namespace MusicianTax.Schema;

/// <summary>A point in normalized page coordinates (origin top-left, y downwards).</summary>
public readonly record struct Point2(double X, double Y);

/// <summary>
/// An axis-aligned box in normalized page coordinates: origin top-left, x to the right,
/// y downwards, all values in [0, 1] relative to the displayed page.
/// </summary>
public readonly record struct BBox(double X0, double Y0, double X1, double Y1)
{
    /// <summary>Decimals kept in serialized coordinates (deterministic across platforms).</summary>
    public const int Precision = 6;

    [JsonIgnore]
    public double Width => X1 - X0;

    [JsonIgnore]
    public double Height => Y1 - Y0;

    [JsonIgnore]
    public double Area => Math.Max(0, Width) * Math.Max(0, Height);

    /// <summary>Round every coordinate to <see cref="Precision"/> decimals.</summary>
    public BBox Rounded() => new(R(X0), R(Y0), R(X1), R(Y1));

    /// <summary>Whether the box lies within [0, 1]² and is not inverted.</summary>
    public bool IsWithinUnit() => X0 >= 0 && Y0 >= 0 && X1 <= 1 && Y1 <= 1 && X0 <= X1 && Y0 <= Y1;

    public BBox Intersect(BBox o) =>
        new(Math.Max(X0, o.X0), Math.Max(Y0, o.Y0), Math.Min(X1, o.X1), Math.Min(Y1, o.Y1));

    public BBox Union(BBox o) =>
        new(Math.Min(X0, o.X0), Math.Min(Y0, o.Y0), Math.Max(X1, o.X1), Math.Max(Y1, o.Y1));

    /// <summary>Clip to the unit square.</summary>
    public BBox ClipToUnit() => Intersect(new BBox(0, 0, 1, 1));

    /// <summary>Intersection over union with another box.</summary>
    public double IoU(BBox o)
    {
        var inter = Intersect(o);
        var i = inter.X1 > inter.X0 && inter.Y1 > inter.Y0 ? inter.Area : 0;
        var u = Area + o.Area - i;
        return u <= 0 ? 0 : i / u;
    }

    /// <summary>The union of several boxes.</summary>
    public static BBox UnionAll(IEnumerable<BBox> boxes)
    {
        BBox? acc = null;
        foreach (var b in boxes)
        {
            acc = acc is { } a ? a.Union(b) : b;
        }

        return acc ?? throw new ArgumentException("No boxes.", nameof(boxes));
    }

    public Point2[] Corners() => [new(X0, Y0), new(X1, Y0), new(X1, Y1), new(X0, Y1)];

    internal static double R(double v) => Math.Round(v, Precision, MidpointRounding.ToEven);
}

/// <summary>Four corners (top-left, top-right, bottom-right, bottom-left) of a warped box.</summary>
public sealed record Quad(Point2 P0, Point2 P1, Point2 P2, Point2 P3)
{
    [JsonIgnore]
    public IReadOnlyList<Point2> Points => [P0, P1, P2, P3];

    /// <summary>The axis-aligned bounding box of the quad.</summary>
    public BBox Bounds() =>
        new(Points.Min(p => p.X), Points.Min(p => p.Y), Points.Max(p => p.X), Points.Max(p => p.Y));

    public Quad Rounded() => new(Rp(P0), Rp(P1), Rp(P2), Rp(P3));

    /// <summary>The (unsigned) area by the shoelace formula.</summary>
    public double Area()
    {
        var pts = Points;
        double s = 0;
        for (var i = 0; i < 4; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % 4];
            s += (a.X * b.Y) - (b.X * a.Y);
        }

        return Math.Abs(s) / 2;
    }

    private static Point2 Rp(Point2 p) => new(BBox.R(p.X), BBox.R(p.Y));
}

/// <summary>
/// A 3×3 projective transform in normalized coordinates, stored row-major. It maps points
/// of a parent page to points of a variant page.
/// </summary>
public sealed record Homography(IReadOnlyList<double> M)
{
    public static readonly Homography Identity = new([1, 0, 0, 0, 1, 0, 0, 0, 1]);

    /// <summary>Apply to a point.</summary>
    public Point2 Apply(Point2 p)
    {
        var w = (M[6] * p.X) + (M[7] * p.Y) + M[8];
        return new Point2(
            ((M[0] * p.X) + (M[1] * p.Y) + M[2]) / w,
            ((M[3] * p.X) + (M[4] * p.Y) + M[5]) / w
        );
    }

    /// <summary>Apply to the corners of a box.</summary>
    public Quad Apply(BBox box)
    {
        var c = box.Corners();
        return new Quad(Apply(c[0]), Apply(c[1]), Apply(c[2]), Apply(c[3]));
    }

    /// <summary>First <paramref name="other"/>, then this.</summary>
    public Homography After(Homography other)
    {
        var r = new double[9];
        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                double s = 0;
                for (var k = 0; k < 3; k++)
                {
                    s += M[(i * 3) + k] * other.M[(k * 3) + j];
                }

                r[(i * 3) + j] = s;
            }
        }

        return new Homography(r).Normalized();
    }

    /// <summary>The inverse transform.</summary>
    public Homography Inverse()
    {
        var m = M;
        var a = m[0];
        var b = m[1];
        var c = m[2];
        var d = m[3];
        var e = m[4];
        var f = m[5];
        var g = m[6];
        var h = m[7];
        var i = m[8];
        var det = (a * ((e * i) - (f * h))) - (b * ((d * i) - (f * g))) + (c * ((d * h) - (e * g)));
        if (Math.Abs(det) < 1e-15)
        {
            throw new InvalidOperationException("The homography is singular.");
        }

        double[] inv =
        [
            (e * i) - (f * h),
            (c * h) - (b * i),
            (b * f) - (c * e),
            (f * g) - (d * i),
            (a * i) - (c * g),
            (c * d) - (a * f),
            (d * h) - (e * g),
            (b * g) - (a * h),
            (a * e) - (b * d),
        ];
        return new Homography([.. inv.Select(v => v / det)]).Normalized();
    }

    /// <summary>Scale so that the last element is 1.</summary>
    public Homography Normalized()
    {
        var s = M[8];
        return Math.Abs(s) < 1e-15 ? this : new Homography([.. M.Select(v => v / s)]);
    }

    /// <summary>Round to a fixed precision for serialization.</summary>
    public Homography Rounded() =>
        new([.. M.Select(v => Math.Round(v, 9, MidpointRounding.ToEven))]);

    public static Homography Translation(double tx, double ty) =>
        new([1, 0, tx, 0, 1, ty, 0, 0, 1]);

    public static Homography Scale(double sx, double sy) => new([sx, 0, 0, 0, sy, 0, 0, 0, 1]);

    /// <summary>Rotation by <paramref name="radians"/> around (cx, cy), in a space with aspect ratio correction.</summary>
    /// <param name="radians">The angle.</param>
    /// <param name="cx">Center x (normalized).</param>
    /// <param name="cy">Center y (normalized).</param>
    /// <param name="aspect">Page height divided by width, so the rotation is rigid on the physical page.</param>
    public static Homography Rotation(double radians, double cx, double cy, double aspect)
    {
        var cos = DetMath.Cos(radians);
        var sin = DetMath.Sin(radians);
        // Work in physical units: y' = y * aspect.
        var toPhys = Scale(1, aspect);
        var fromPhys = Scale(1, 1 / aspect);
        var rot = new Homography([cos, -sin, 0, sin, cos, 0, 0, 0, 1]);
        return Translation(cx, cy)
            .After(fromPhys)
            .After(rot)
            .After(toPhys)
            .After(Translation(-cx, -cy));
    }

    /// <summary>The homography that maps four source points to four destination points.</summary>
    public static Homography FromPoints(IReadOnlyList<Point2> src, IReadOnlyList<Point2> dst)
    {
        // Solve the 8x8 linear system with Gaussian elimination.
        var a = new double[8, 9];
        for (var k = 0; k < 4; k++)
        {
            var (x, y) = (src[k].X, src[k].Y);
            var (u, v) = (dst[k].X, dst[k].Y);
            double[] r1 = [x, y, 1, 0, 0, 0, -u * x, -u * y, u];
            double[] r2 = [0, 0, 0, x, y, 1, -v * x, -v * y, v];
            for (var j = 0; j < 9; j++)
            {
                a[2 * k, j] = r1[j];
                a[(2 * k) + 1, j] = r2[j];
            }
        }

        for (var col = 0; col < 8; col++)
        {
            var pivot = col;
            for (var r = col + 1; r < 8; r++)
            {
                if (Math.Abs(a[r, col]) > Math.Abs(a[pivot, col]))
                {
                    pivot = r;
                }
            }

            for (var j = 0; j < 9; j++)
            {
                (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
            }

            var p = a[col, col];
            if (Math.Abs(p) < 1e-15)
            {
                throw new InvalidOperationException("Degenerate point correspondence.");
            }

            for (var j = col; j < 9; j++)
            {
                a[col, j] /= p;
            }

            for (var r = 0; r < 8; r++)
            {
                if (r == col)
                {
                    continue;
                }

                var f = a[r, col];
                for (var j = col; j < 9; j++)
                {
                    a[r, j] -= f * a[col, j];
                }
            }
        }

        var h = new double[9];
        for (var i = 0; i < 8; i++)
        {
            h[i] = a[i, 8];
        }

        h[8] = 1;
        return new Homography(h);
    }
}

/// <summary>Conversions between normalized page coordinates and PDF user space.</summary>
public static class PdfCoordinates
{
    /// <summary>
    /// Convert a normalized box (origin top-left, y downwards) to PDF user space of an
    /// unrotated page (origin bottom-left, y upwards, points). Returns (left, bottom, right, top).
    /// </summary>
    public static (double Left, double Bottom, double Right, double Top) ToPdfUserSpace(
        BBox box,
        double widthPt,
        double heightPt
    ) => (box.X0 * widthPt, (1 - box.Y1) * heightPt, box.X1 * widthPt, (1 - box.Y0) * heightPt);

    /// <summary>The inverse of <see cref="ToPdfUserSpace"/>.</summary>
    public static BBox FromPdfUserSpace(
        double left,
        double bottom,
        double right,
        double top,
        double widthPt,
        double heightPt
    ) => new(left / widthPt, 1 - (top / heightPt), right / widthPt, 1 - (bottom / heightPt));
}

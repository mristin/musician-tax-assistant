using MusicianTax.Schema;

namespace MusicianTax.Rendering;

/// <summary>The semantic tag of a text operation.</summary>
/// <param name="Role">Label, value, header, static, logo or marker.</param>
/// <param name="FieldPath">The field path for values (<c>gross_total</c>), <c>label:&lt;field&gt;</c> for labels, or null.</param>
public sealed record Tag(TokenRole Role, string? FieldPath = null)
{
    public static readonly Tag Static = new(TokenRole.Static);
    public static readonly Tag Header = new(TokenRole.Header);
    public static readonly Tag Logo = new(TokenRole.Logo);
    public static readonly Tag Marker = new(TokenRole.Marker);

    public static Tag Value(string path) => new(TokenRole.Value, path);

    public static Tag Label(string path) => new(TokenRole.Label, "label:" + path);
}

/// <summary>A page size in points.</summary>
public readonly record struct PageSize(double Width, double Height)
{
    public static readonly PageSize A4 = new(595.276, 841.89);
    public static readonly PageSize A4Landscape = new(841.89, 595.276);
    public static readonly PageSize A5 = new(419.528, 595.276);
    public static readonly PageSize Letter = new(612, 792);

    /// <summary>An 80 mm thermal receipt of variable length.</summary>
    public static PageSize Thermal(double height) => new(226.772, height);
}

/// <summary>A drawing operation on one page, in points with origin top-left.</summary>
public abstract record DrawOp(int Page);

/// <summary>A run of text without line breaks, drawn left-aligned at (X, Baseline).</summary>
public sealed record TextOp(
    int Page,
    double X,
    double Baseline,
    string Text,
    FontRef Font,
    double Size,
    string Color,
    Tag Tag
) : DrawOp(Page);

/// <summary>A straight line.</summary>
public sealed record LineOp(
    int Page,
    double X1,
    double Y1,
    double X2,
    double Y2,
    double Width,
    string Color
) : DrawOp(Page);

/// <summary>A rectangle (filled and/or stroked).</summary>
public sealed record RectOp(
    int Page,
    double X,
    double Y,
    double W,
    double H,
    string? Fill,
    string? Stroke,
    double StrokeWidth
) : DrawOp(Page);

/// <summary>A filled or stroked circle.</summary>
public sealed record CircleOp(
    int Page,
    double Cx,
    double Cy,
    double R,
    string? Fill,
    string? Stroke,
    double StrokeWidth
) : DrawOp(Page);

/// <summary>An open polyline.</summary>
public sealed record PolylineOp(
    int Page,
    IReadOnlyList<(double X, double Y)> Points,
    double Width,
    string Color
) : DrawOp(Page);

/// <summary>The output of a layout family: pages and draw operations.</summary>
public sealed record Layout(
    IReadOnlyList<PageSize> Pages,
    IReadOnlyList<DrawOp> Ops,
    IReadOnlyList<string> HardCases
);

/// <summary>Geometry helpers for draw operations.</summary>
public static class OpGeometry
{
    /// <summary>The bounding box of a graphic operation in points (left, top, right, bottom).</summary>
    public static (double L, double T, double R, double B) Bounds(DrawOp op) =>
        op switch
        {
            LineOp l => (
                Math.Min(l.X1, l.X2) - (l.Width / 2),
                Math.Min(l.Y1, l.Y2) - (l.Width / 2),
                Math.Max(l.X1, l.X2) + (l.Width / 2),
                Math.Max(l.Y1, l.Y2) + (l.Width / 2)
            ),
            RectOp r => (
                r.X - r.StrokeWidth,
                r.Y - r.StrokeWidth,
                r.X + r.W + r.StrokeWidth,
                r.Y + r.H + r.StrokeWidth
            ),
            CircleOp c => (
                c.Cx - c.R - c.StrokeWidth,
                c.Cy - c.R - c.StrokeWidth,
                c.Cx + c.R + c.StrokeWidth,
                c.Cy + c.R + c.StrokeWidth
            ),
            PolylineOp p => (
                p.Points.Min(q => q.X) - p.Width,
                p.Points.Min(q => q.Y) - p.Width,
                p.Points.Max(q => q.X) + p.Width,
                p.Points.Max(q => q.Y) + p.Width
            ),
            _ => throw new ArgumentException("Not a graphic op.", nameof(op)),
        };
}

using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class GeometryTests
{
    [Fact]
    public void Pdf_user_space_round_trip()
    {
        var box = new BBox(0.1, 0.2, 0.5, 0.25);
        var (l, b, r, t) = PdfCoordinates.ToPdfUserSpace(box, 595.28, 841.89);
        Assert.Equal(59.528, l, 6);
        Assert.Equal(0.75 * 841.89, b, 6);
        Assert.Equal(0.8 * 841.89, t, 6);
        var back = PdfCoordinates.FromPdfUserSpace(l, b, r, t, 595.28, 841.89);
        Assert.Equal(box.X0, back.X0, 9);
        Assert.Equal(box.Y0, back.Y0, 9);
        Assert.Equal(box.X1, back.X1, 9);
        Assert.Equal(box.Y1, back.Y1, 9);
    }

    [Fact]
    public void IoU_of_identical_and_disjoint_boxes()
    {
        var a = new BBox(0, 0, 0.5, 0.5);
        Assert.Equal(1.0, a.IoU(a), 9);
        Assert.Equal(0.0, a.IoU(new BBox(0.6, 0.6, 0.7, 0.7)), 9);
    }

    [Fact]
    public void Homography_from_points_maps_the_points()
    {
        Point2[] src = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
        Point2[] dst = [new(0.05, 0.02), new(0.97, 0.0), new(1.0, 0.98), new(0.01, 1.0)];
        var h = Homography.FromPoints(src, dst);
        for (var i = 0; i < 4; i++)
        {
            var p = h.Apply(src[i]);
            Assert.Equal(dst[i].X, p.X, 9);
            Assert.Equal(dst[i].Y, p.Y, 9);
        }
    }

    [Fact]
    public void Rotation_keeps_the_center_and_inverse_undoes_it()
    {
        var h = Homography.Rotation(0.05, 0.5, 0.5, 1.414);
        var c = h.Apply(new Point2(0.5, 0.5));
        Assert.Equal(0.5, c.X, 9);
        Assert.Equal(0.5, c.Y, 9);
        var p = new Point2(0.2, 0.7);
        var back = h.Inverse().Apply(h.Apply(p));
        Assert.Equal(p.X, back.X, 9);
        Assert.Equal(p.Y, back.Y, 9);
    }

    [Property(MaxTest = 200)]
    public Property Transformed_box_bounds_contain_the_transformed_quad(
        NormalFloat angle,
        NormalFloat tx,
        NormalFloat ty
    )
    {
        var a = (double)angle % 0.2;
        var h = Homography
            .Translation((double)tx % 0.05, (double)ty % 0.05)
            .After(Homography.Rotation(a, 0.5, 0.5, 1.4));
        var box = new BBox(0.2, 0.3, 0.4, 0.35);
        var quad = h.Apply(box);
        var bounds = quad.Bounds();
        var center = h.Apply(new Point2((box.X0 + box.X1) / 2, (box.Y0 + box.Y1) / 2));
        var inside =
            center.X >= bounds.X0
            && center.X <= bounds.X1
            && center.Y >= bounds.Y0
            && center.Y <= bounds.Y1;
        // A rigid motion keeps the area (up to the aspect correction, which is exact here).
        var areaKept = Math.Abs(quad.Area() - box.Area) < 1e-9;
        return (inside && areaKept).ToProperty();
    }
}

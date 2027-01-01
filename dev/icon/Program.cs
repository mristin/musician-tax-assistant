// Renders the application icon from one vector definition on a 256 × 256 grid:
// a navy tile (the toolbar colour), a white sheet with a folded corner and a blue
// pair of beamed eighth notes. Writes icon.svg, PNGs and a multi-size icon.ico.
//
// Usage: dotnet run --project dev/icon -- <output directory> [--package]
// The repository keeps icon.ico and icon.png in src/MusicianTax.Desktop/Assets and
// icon.svg in docs/images. With --package (used by dev/publish.py), it also writes the
// macOS icon.icns and the PNG sizes of the Linux icon theme (icon-<n>.png); those are
// generated at packaging time and not kept in the repository.

using System.Globalization;
using System.Text;
using SkiaSharp;

namespace MusicianTax.Icon;

internal static class Program
{
    private const string Navy = "#1E2A3A";
    private const string Paper = "#FFFFFF";
    private const string Fold = "#C9D6E8";
    private const string Blue = "#1F6FEB";

    private static readonly int[] IcoSizes = [16, 24, 32, 48, 64, 128, 256];

    // The sizes of the hicolor icon theme that desktop environments look up.
    private static readonly int[] LinuxSizes = [16, 24, 32, 48, 64, 128, 256, 512];

    // PNG entries of an ICNS file: OSType and pixel size (the @2x types hold double sizes).
    private static readonly (string Type, int Size)[] IcnsEntries =
    [
        ("icp4", 16),
        ("icp5", 32),
        ("icp6", 64),
        ("ic07", 128),
        ("ic08", 256),
        ("ic09", 512),
        ("ic10", 1024),
        ("ic11", 32),
        ("ic12", 64),
        ("ic13", 256),
        ("ic14", 512),
    ];

    // Every shape as SVG path data, so the SVG and the bitmaps share one source.
    private static readonly (string Fill, string Data)[] Shapes =
    [
        // Tile with rounded corners.
        (
            Navy,
            "M64 8H192A56 56 0 0 1 248 64V192A56 56 0 0 1 192 248H64A56 56 0 0 1 8 192V64A56 56 0 0 1 64 8Z"
        ),
        // Sheet with the top right corner cut off.
        (
            Paper,
            "M70 36H154L198 80V210A10 10 0 0 1 188 220H70A10 10 0 0 1 60 210V46A10 10 0 0 1 70 36Z"
        ),
        // Folded corner.
        (Fold, "M154 36V72A8 8 0 0 0 162 80H198Z"),
        // Stems and beam of the two eighth notes.
        (Blue, "M117 104L177 90V112L117 126Z"),
        (Blue, "M117 104H129V176H117Z"),
        (Blue, "M165 93H177V164H165Z"),
        // Note heads: ellipses tilted by -20°, approximated by arcs.
        (Blue, Ellipse(104, 177, 20, 14, -20)),
        (Blue, Ellipse(152, 165, 20, 14, -20)),
    ];

    private static int Main(string[] args)
    {
        if (args.Length is < 1 or > 2 || (args.Length == 2 && args[1] != "--package"))
        {
            Console.Error.WriteLine(
                "Usage: dotnet run --project dev/icon -- <output directory> [--package]"
            );
            return 2;
        }

        var outDir = args[0];
        Directory.CreateDirectory(outDir);

        File.WriteAllText(Path.Combine(outDir, "icon.svg"), Svg());

        var pngs = new List<(int Size, byte[] Png)>();
        foreach (var size in IcoSizes)
        {
            pngs.Add((size, Render(size)));
        }

        File.WriteAllBytes(Path.Combine(outDir, "icon.png"), pngs.Single(p => p.Size == 256).Png);
        File.WriteAllBytes(Path.Combine(outDir, "icon.ico"), Ico(pngs));
        Console.WriteLine($"Wrote icon.svg, icon.png and icon.ico to {outDir}");

        if (args.Length == 2)
        {
            var cache = new Dictionary<int, byte[]>();
            byte[] Png(int size)
            {
                if (!cache.TryGetValue(size, out var png))
                {
                    png = Render(size);
                    cache[size] = png;
                }

                return png;
            }

            foreach (var size in LinuxSizes)
            {
                File.WriteAllBytes(Path.Combine(outDir, $"icon-{size}.png"), Png(size));
            }

            File.WriteAllBytes(
                Path.Combine(outDir, "icon.icns"),
                Icns([.. IcnsEntries.Select(e => (e.Type, Png(e.Size)))])
            );
            Console.WriteLine(
                $"Wrote icon.icns and icon-<n>.png for n in {string.Join(", ", LinuxSizes)} to {outDir}"
            );
        }

        return 0;
    }

    private static string Ellipse(double cx, double cy, double rx, double ry, double degrees)
    {
        var a = degrees * Math.PI / 180;
        var dx = rx * Math.Cos(a);
        var dy = rx * Math.Sin(a);
        string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var rot = F(degrees);
        return $"M{F(cx - dx)} {F(cy - dy)}"
            + $"A{F(rx)} {F(ry)} {rot} 1 0 {F(cx + dx)} {F(cy + dy)}"
            + $"A{F(rx)} {F(ry)} {rot} 1 0 {F(cx - dx)} {F(cy - dy)}Z";
    }

    private static string Svg()
    {
        var sb = new StringBuilder();
        sb.Append(
            "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 256 256\" width=\"256\" height=\"256\">\n"
        );
        sb.Append("  <!-- Generated by dev/icon; edit the shapes there, not here. -->\n");
        foreach (var (fill, data) in Shapes)
        {
            sb.Append($"  <path fill=\"{fill}\" d=\"{data}\"/>\n");
        }

        sb.Append("</svg>\n");
        return sb.ToString();
    }

    private static byte[] Render(int size)
    {
        var info = new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(size / 256f);
        foreach (var (fill, data) in Shapes)
        {
            using var path = SKPath.ParseSvgPathData(data)
                ?? throw new InvalidOperationException($"Invalid path data: {data}");
            using var paint = new SKPaint
            {
                Color = SKColor.Parse(fill),
                IsAntialias = true,
                Style = SKPaintStyle.Fill,
            };
            canvas.DrawPath(path, paint);
        }

        using var image = surface.Snapshot();
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        return encoded.ToArray();
    }

    // An Apple icon image (ICNS): the magic "icns" and the file length, then one entry per
    // size, each a 4-byte type, its length (including the 8-byte header) and a PNG. All
    // numbers are big-endian. macOS reads PNG entries since 10.7.
    private static byte[] Icns(List<(string Type, byte[] Png)> entries)
    {
        using var stream = new MemoryStream();
        void WriteType(string type) => stream.Write(Encoding.ASCII.GetBytes(type));
        void WriteLength(int value)
        {
            Span<byte> bytes = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes, value);
            stream.Write(bytes);
        }

        WriteType("icns");
        WriteLength(8 + entries.Sum(e => 8 + e.Png.Length));
        foreach (var (type, png) in entries)
        {
            WriteType(type);
            WriteLength(8 + png.Length);
            stream.Write(png);
        }

        return stream.ToArray();
    }

    // An ICO file whose entries are PNG images (supported since Windows Vista, and by Skia).
    private static byte[] Ico(List<(int Size, byte[] Png)> images)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0); // reserved
        writer.Write((ushort)1); // type: icon
        writer.Write((ushort)images.Count);

        var offset = 6 + (16 * images.Count);
        foreach (var (size, png) in images)
        {
            writer.Write((byte)(size >= 256 ? 0 : size)); // width, 0 means 256
            writer.Write((byte)(size >= 256 ? 0 : size)); // height
            writer.Write((byte)0); // palette colours
            writer.Write((byte)0); // reserved
            writer.Write((ushort)1); // colour planes
            writer.Write((ushort)32); // bits per pixel
            writer.Write(png.Length);
            writer.Write(offset);
            offset += png.Length;
        }

        foreach (var (_, png) in images)
        {
            writer.Write(png);
        }

        writer.Flush();
        return stream.ToArray();
    }
}

using System.Collections.Concurrent;
using SkiaSharp;

namespace MusicianTax.Rendering;

/// <summary>The style of a font within a family.</summary>
public enum FontStyle
{
    Regular,
    Bold,
    Italic,
}

/// <summary>A bundled font: family key and style.</summary>
public readonly record struct FontRef(string Family, FontStyle Style = FontStyle.Regular)
{
    public FontRef Bold => this with { Style = FontStyle.Bold };

    public FontRef Regular => this with { Style = FontStyle.Regular };
}

/// <summary>
/// The bundled fonts. Text is measured with linear metrics, without hinting or kerning,
/// so widths are a pure function of the font file and are identical on every platform.
/// </summary>
public sealed class FontRegistry : IDisposable
{
    /// <summary>The size at which advances are measured; widths scale linearly.</summary>
    private const float ReferenceSize = 1000f;

    private static readonly Dictionary<
        string,
        (string Regular, string Bold, string? Italic)
    > Files = new(StringComparer.Ordinal)
    {
        ["dejavu_sans"] = ("DejaVuSans.ttf", "DejaVuSans-Bold.ttf", null),
        ["dejavu_serif"] = ("DejaVuSerif.ttf", "DejaVuSerif-Bold.ttf", "DejaVuSerif-Italic.ttf"),
        ["dejavu_mono"] = ("DejaVuSansMono.ttf", "DejaVuSansMono-Bold.ttf", null),
        // Subsets of Liberation, renamed because "Liberation" is a Reserved Font Name.
        ["liberation_sans"] = ("MtaxLSans-Regular.ttf", "MtaxLSans-Bold.ttf", null),
        ["liberation_serif"] = ("MtaxLSerif-Regular.ttf", "MtaxLSerif-Bold.ttf", null),
        ["liberation_mono"] = ("MtaxLMono-Regular.ttf", "MtaxLMono-Bold.ttf", null),
        ["noto_sans"] = ("NotoSans-Regular.ttf", "NotoSans-Bold.ttf", null),
        ["noto_serif"] = ("NotoSerif-Regular.ttf", "NotoSerif-Bold.ttf", null),
    };

    private static readonly Lazy<FontRegistry> LazyDefault = new(() =>
        new FontRegistry(DefaultDirectory())
    );

    private readonly Dictionary<FontRef, SKTypeface> _typefaces = [];
    private readonly ConcurrentDictionary<(FontRef, string), double> _widthCache = new();
    private readonly ThreadLocal<Dictionary<FontRef, SKFont>> _fonts = new(() => []);
    private readonly Dictionary<FontRef, (double Ascent, double Descent)> _metrics = [];

    public FontRegistry(string directory)
    {
        foreach (var (family, (regular, bold, italic)) in Files)
        {
            _typefaces[new FontRef(family)] = Load(directory, regular);
            _typefaces[new FontRef(family, FontStyle.Bold)] = Load(directory, bold);
            if (italic is not null)
            {
                _typefaces[new FontRef(family, FontStyle.Italic)] = Load(directory, italic);
            }
        }

        foreach (var f in _typefaces.Keys)
        {
            using var font = NewFont(_typefaces[f], ReferenceSize);
            var m = font.Metrics;
            _metrics[f] = (-m.Ascent / ReferenceSize, m.Descent / ReferenceSize);
        }
    }

    /// <summary>The fonts next to the executable (copied from <c>assets/fonts</c>).</summary>
    public static FontRegistry Default => LazyDefault.Value;

    public static IReadOnlyCollection<string> FamilyKeys => Files.Keys;

    public static string DefaultDirectory() => Path.Combine(AppContext.BaseDirectory, "fonts");

    /// <summary>The typeface of a font (italic falls back to regular).</summary>
    public SKTypeface Typeface(FontRef f) =>
        _typefaces.TryGetValue(f, out var t) ? t : _typefaces[f with { Style = FontStyle.Regular }];

    /// <summary>The advance width of <paramref name="text"/> in points.</summary>
    public double Measure(string text, FontRef f, double size)
    {
        if (text.Length == 0)
        {
            return 0;
        }

        var w = _widthCache.GetOrAdd((Resolve(f), text), key =>
        {
            // The bundled fonts are subsets (dev/subset_fonts.py): a missing glyph would be
            // drawn as a box, so it is an error, not a silent fallback.
            var typeface = Typeface(key.Item1);
            if (!typeface.ContainsGlyphs(key.Item2))
            {
                var missing = key
                    .Item2.Where(c => !typeface.ContainsGlyph(c))
                    .Distinct()
                    .Select(c => $"U+{(int)c:X4}");
                throw new InvalidOperationException(
                    $"Font {key.Item1} has no glyph for {string.Join(", ", missing)} in '{key.Item2}'; extend dev/subset_fonts.py."
                );
            }

            return Font(key.Item1).MeasureText(key.Item2);
        });
        return w * size / ReferenceSize;
    }

    /// <summary>Ascent and descent per point of font size (both positive).</summary>
    public (double Ascent, double Descent) Metrics(FontRef f) => _metrics[Resolve(f)];

    /// <summary>A Skia font for drawing at <paramref name="size"/>, configured like the measurements.</summary>
    public SKFont CreateFont(FontRef f, double size) => NewFont(Typeface(f), (float)size);

    public void Dispose()
    {
        _fonts.Dispose();
        foreach (var t in _typefaces.Values)
        {
            t.Dispose();
        }
    }

    private FontRef Resolve(FontRef f) =>
        _typefaces.ContainsKey(f) ? f : f with { Style = FontStyle.Regular };

    private SKFont Font(FontRef f)
    {
        var dict = _fonts.Value!;
        if (!dict.TryGetValue(f, out var font))
        {
            font = NewFont(_typefaces[f], ReferenceSize);
            dict[f] = font;
        }

        return font;
    }

    private static SKFont NewFont(SKTypeface typeface, float size) =>
        new(typeface, size)
        {
            Hinting = SKFontHinting.None,
            Subpixel = true,
            LinearMetrics = true,
            Edging = SKFontEdging.Antialias,
            BaselineSnap = false,
            ForceAutoHinting = false,
        };

    private static SKTypeface Load(string directory, string file)
    {
        var path = Path.Combine(directory, file);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Bundled font not found: {path}", path);
        }

        using (var fs = File.OpenRead(path))
        {
            var head = new byte[7];
            if (fs.Read(head, 0, 7) == 7 && System.Text.Encoding.ASCII.GetString(head) == "version")
            {
                throw new InvalidOperationException(
                    $"{path} is a Git LFS pointer. Run `git lfs install && git lfs pull`."
                );
            }
        }

        return SKTypeface.FromFile(path)
            ?? throw new InvalidOperationException($"Cannot load font {path}");
    }
}

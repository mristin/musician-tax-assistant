using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Rendering;

/// <summary>Horizontal alignment of a text run.</summary>
public enum Align
{
    Left,
    Right,
    Center,
}

/// <summary>A piece of inline text with an optional tag (for paragraphs).</summary>
public sealed record Seg(string Text, Tag? Tag = null);

/// <summary>A table column. <paramref name="Width"/> is in points.</summary>
public sealed record Column(
    string Header,
    double Width,
    Align Align = Align.Left,
    bool Wrap = false
);

/// <summary>A table cell.</summary>
public sealed record Cell(string Text, Tag? Tag = null, FontRef? Font = null)
{
    public static readonly Cell Empty = new("");
}

/// <summary>The look of a table.</summary>
public sealed record TableStyle
{
    public required FontRef Font { get; init; }

    public double Size { get; init; } = 9;

    public double Padding { get; init; } = 3;

    public string? HeaderFill { get; init; }

    public string HeaderColor { get; init; } = "#000000";

    public string? ZebraFill { get; init; }

    public string? RuleColor { get; init; } = "#999999";

    public bool Grid { get; init; }

    public bool HeaderBold { get; init; } = true;
}

/// <summary>A carry-over row ("Übertrag") at a page break of a table.</summary>
/// <param name="Label">The printed label.</param>
/// <param name="Column">The column index of the amount.</param>
/// <param name="AmountAfterRows">The printed running amount after the given number of rows.</param>
public sealed record CarryOver(string Label, int Column, Func<int, string> AmountAfterRows);

/// <summary>
/// Builds a <see cref="Layout"/>: a cursor-based page composer that measures text with the
/// bundled fonts, wraps lines, paginates and emits tagged draw operations.
/// </summary>
public sealed class Composer
{
    private readonly List<PageSize> _pages = [];
    private readonly List<DrawOp> _ops = [];
    private readonly List<string> _hardCases = [];
    private readonly Action<Composer>? _onNewPage;

    public Composer(
        FontRegistry fonts,
        PageSize size,
        double marginLeft,
        double marginTop,
        double marginRight,
        double marginBottom,
        Action<Composer>? onNewPage = null
    )
    {
        Fonts = fonts;
        Size = size;
        MarginLeft = Math.Max(marginLeft, 14);
        MarginTop = Math.Max(marginTop, MinVerticalMargin);
        MarginRight = Math.Max(marginRight, 14);
        MarginBottom = Math.Max(marginBottom, MinVerticalMargin);
        _onNewPage = onNewPage;
        _pages.Add(size);
        Y = MarginTop;
    }

    /// <summary>Content never enters the top and bottom strips: they belong to the synthetic marker.</summary>
    public const double MinVerticalMargin = 16;

    public FontRegistry Fonts { get; }

    public PageSize Size { get; private set; }

    public double MarginLeft { get; }

    public double MarginTop { get; }

    public double MarginRight { get; }

    public double MarginBottom { get; }

    /// <summary>The current page (1-based).</summary>
    public int Page => _pages.Count;

    public int PageCount => _pages.Count;

    /// <summary>The vertical cursor (top of the next block) in points.</summary>
    public double Y { get; set; }

    public double Left => MarginLeft;

    public double Right => Size.Width - MarginRight;

    public double Top => MarginTop;

    public double Bottom => Size.Height - MarginBottom;

    public double Width => Right - Left;

    /// <summary>Extra space kept free at the bottom of each page (e.g. for a footer).</summary>
    public double FooterReserve { get; set; }

    public double Measure(string text, FontRef f, double size) => Fonts.Measure(text, f, size);

    public double Ascent(FontRef f, double size) => Fonts.Metrics(f).Ascent * size;

    public double Descent(FontRef f, double size) => Fonts.Metrics(f).Descent * size;

    /// <summary>The line height used for a font size.</summary>
    public static double LineHeight(double size) => size * 1.32;

    public void NoteHardCase(string name)
    {
        if (!_hardCases.Contains(name))
        {
            _hardCases.Add(name);
        }
    }

    public void NewPage(PageSize? size = null)
    {
        Size = size ?? Size;
        _pages.Add(Size);
        Y = MarginTop;
        _onNewPage?.Invoke(this);
    }

    /// <summary>Start a new page if <paramref name="height"/> does not fit. Returns whether it did.</summary>
    public bool EnsureSpace(double height)
    {
        if (Y + height <= Bottom - FooterReserve)
        {
            return false;
        }

        NewPage();
        return true;
    }

    public void Gap(double h) => Y += h;

    // ---- Primitives -------------------------------------------------------------------------

    /// <summary>Draw a single-line text run. Returns its width. Empty text draws nothing.</summary>
    public double Text(
        double x,
        double baseline,
        string text,
        FontRef font,
        double size,
        Tag? tag = null,
        string color = "#000000",
        Align align = Align.Left,
        int? page = null
    )
    {
        text = Normalize(text);
        if (text.Length == 0)
        {
            return 0;
        }

        var w = Measure(text, font, size);
        var left = align switch
        {
            Align.Right => x - w,
            Align.Center => x - (w / 2),
            _ => x,
        };
        _ops.Add(
            new TextOp(page ?? Page, left, baseline, text, font, size, color, tag ?? Tag.Static)
        );
        return w;
    }

    /// <summary>Draw a line of text at the cursor and advance it.</summary>
    public double Line(
        string text,
        FontRef font,
        double size,
        Tag? tag = null,
        double? x = null,
        string color = "#000000",
        Align align = Align.Left,
        double? lineHeight = null
    )
    {
        var lh = lineHeight ?? LineHeight(size);
        if (x is null && Measure(Normalize(text), font, size) > Width)
        {
            // Too wide for the page: wrap at spaces; a single word that is still too wide
            // is drawn smaller. Every part keeps the tag, so the entity stays one run.
            var parts = Wrap(text, font, size, Width);
            var widest = 0.0;
            foreach (var part in parts)
            {
                var partSize = Math.Min(
                    size,
                    Math.Floor(size * Width / Measure(part, font, size) * 10) / 10
                );
                widest = Math.Max(widest, Line(part, font, partSize, tag, null, color, align, lh));
            }

            return widest;
        }

        EnsureSpace(lh);
        var baseline = Y + Ascent(font, size);
        var anchor = x
            ?? (
                align switch
                {
                    Align.Right => Right,
                    Align.Center => (Left + Right) / 2,
                    _ => Left,
                }
            );
        var w = Text(anchor, baseline, text, font, size, tag, color, align);
        Y += lh;
        return w;
    }

    public void Rule(
        double y,
        double x1,
        double x2,
        double width = 0.5,
        string color = "#000000"
    ) => _ops.Add(new LineOp(Page, x1, y, x2, y, width, color));

    public void LineSegment(
        double x1,
        double y1,
        double x2,
        double y2,
        double width = 0.5,
        string color = "#000000"
    ) => _ops.Add(new LineOp(Page, x1, y1, x2, y2, width, color));

    public void Rect(
        double x,
        double y,
        double w,
        double h,
        string? fill,
        string? stroke = null,
        double strokeWidth = 0.5
    ) => _ops.Add(new RectOp(Page, x, y, w, h, fill, stroke, stroke is null ? 0 : strokeWidth));

    public void Circle(
        double cx,
        double cy,
        double r,
        string? fill,
        string? stroke = null,
        double strokeWidth = 0.5
    ) => _ops.Add(new CircleOp(Page, cx, cy, r, fill, stroke, stroke is null ? 0 : strokeWidth));

    public void Polyline(IReadOnlyList<(double X, double Y)> points, double width, string color) =>
        _ops.Add(new PolylineOp(Page, points, width, color));

    // ---- Flow blocks ------------------------------------------------------------------------

    /// <summary>
    /// A wrapped paragraph of tagged segments. Words keep the tag of their segment; a line
    /// is emitted as one text run per tag, so every value stays one entity.
    /// </summary>
    public void Paragraph(
        IReadOnlyList<Seg> segs,
        FontRef font,
        double size,
        double? x = null,
        double? width = null,
        string color = "#000000",
        double? lineHeight = null,
        Align align = Align.Left
    )
    {
        var left = x ?? Left;
        var maxW = width ?? (Right - left);
        var lh = lineHeight ?? LineHeight(size);
        var words = new List<(string Word, Tag? Tag)>();
        foreach (var seg in segs)
        {
            foreach (var w in Normalize(seg.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                words.Add((w, seg.Tag));
            }
        }

        var space = Measure(" ", font, size);
        var i = 0;
        while (i < words.Count)
        {
            // Greedy line fill.
            var line = new List<(string Word, Tag? Tag)> { words[i] };
            var lineW = Measure(words[i].Word, font, size);
            var j = i + 1;
            while (j < words.Count)
            {
                var ww = Measure(words[j].Word, font, size);
                if (lineW + space + ww > maxW)
                {
                    break;
                }

                line.Add(words[j]);
                lineW += space + ww;
                j++;
            }

            EnsureSpace(lh);
            var baseline = Y + Ascent(font, size);
            var cursorX = align switch
            {
                Align.Right => left + maxW - lineW,
                Align.Center => left + ((maxW - lineW) / 2),
                _ => left,
            };
            // Group consecutive words with the same tag into one run.
            var k = 0;
            while (k < line.Count)
            {
                var tag = line[k].Tag;
                var run = new List<string> { line[k].Word };
                var m = k + 1;
                while (m < line.Count && Equals(line[m].Tag, tag))
                {
                    run.Add(line[m].Word);
                    m++;
                }

                var text = string.Join(' ', run);
                var w = Text(cursorX, baseline, text, font, size, tag, color);
                cursorX += w + space;
                k = m;
            }

            Y += lh;
            i = j;
        }
    }

    /// <summary>Wrap a plain string into lines that fit <paramref name="width"/>.</summary>
    public List<string> Wrap(string text, FontRef font, double size, double width)
    {
        var lines = new List<string>();
        var current = "";
        foreach (var word in Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && Measure(candidate, font, size) > width)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines.Count == 0 ? [""] : lines;
    }

    /// <summary>
    /// Label/value rows: label left, value at <paramref name="valueX"/> (or right-aligned at
    /// <paramref name="valueRight"/>). Rows with an empty value are skipped.
    /// </summary>
    public void KeyValues(
        IReadOnlyList<(string Label, string Value, string Field)> rows,
        FontRef font,
        double size,
        double x,
        double? valueX = null,
        double? valueRight = null,
        bool boldLabels = false,
        string labelColor = "#000000"
    )
    {
        foreach (var (label, value, field) in rows)
        {
            if (value.Length == 0)
            {
                continue;
            }

            var lh = LineHeight(size);
            EnsureSpace(lh);
            var baseline = Y + Ascent(font, size);
            var labelFont = boldLabels ? font.Bold : font;
            var valueStart = valueRight is { } right
                ? right - Measure(value, font, size)
                : valueX ?? (x + 90);
            var available = valueStart - x - 4;
            var labelWidth = Measure(label, labelFont, size);
            var labelSize = size;
            var valueOnNextLine = false;
            if (labelWidth > available)
            {
                // The label would run into the value: draw it smaller, or, if that would
                // make it too small, put the value on its own line.
                if (available > 0 && size * available / labelWidth >= 0.75 * size)
                {
                    labelSize = Math.Floor(size * available / labelWidth * 10) / 10;
                }
                else
                {
                    valueOnNextLine = true;
                }
            }

            Text(x, baseline, label, labelFont, labelSize, Tag.Label(field), labelColor);
            if (valueOnNextLine)
            {
                Y += lh;
                EnsureSpace(lh);
                baseline = Y + Ascent(font, size);
            }

            if (valueRight is { } vr)
            {
                Text(vr, baseline, value, font, size, Tag.Value(field), align: Align.Right);
            }
            else
            {
                Text(valueX ?? (x + 90), baseline, value, font, size, Tag.Value(field));
            }

            Y += lh;
        }
    }

    /// <summary>
    /// A table with a header row repeated on every page, wrapped cells, page breaks between
    /// rows and optional carry-over rows. Returns the number of page breaks.
    /// </summary>
    public int Table(
        IReadOnlyList<Column> columns,
        IReadOnlyList<Cell[]> rows,
        TableStyle style,
        double? x = null,
        CarryOver? carry = null
    )
    {
        var left = x ?? Left;
        var totalW = columns.Sum(c => c.Width);
        var lh = LineHeight(style.Size);
        var breaks = 0;
        var headerFont = style.HeaderBold ? style.Font.Bold : style.Font;

        void Header()
        {
            var h = lh + (2 * style.Padding);
            if (style.HeaderFill is { } fill)
            {
                Rect(left, Y, totalW, h, fill);
            }

            var baseline = Y + style.Padding + Ascent(headerFont, style.Size);
            var cx = left;
            foreach (var c in columns)
            {
                var hx = c.Align switch
                {
                    Align.Right => cx + c.Width - style.Padding,
                    Align.Center => cx + (c.Width / 2),
                    _ => cx + style.Padding,
                };
                if (Measure(c.Header, headerFont, style.Size) <= c.Width - style.Padding)
                {
                    Text(
                        hx,
                        baseline,
                        c.Header,
                        headerFont,
                        style.Size,
                        Tag.Header,
                        style.HeaderColor,
                        c.Align
                    );
                }

                cx += c.Width;
            }

            Y += h;
            if (style.RuleColor is { } rc)
            {
                Rule(Y, left, left + totalW, 0.6, rc);
            }
        }

        void CarryRow(int rowsSoFar)
        {
            var h = lh + (2 * style.Padding);
            var baseline = Y + style.Padding + Ascent(style.Font, style.Size);
            Text(
                left + style.Padding,
                baseline,
                carry!.Label,
                style.Font.Bold,
                style.Size,
                Tag.Label("carry_over")
            );
            var colX = left + columns.Take(carry.Column).Sum(c => c.Width);
            var col = columns[carry.Column];
            Text(
                colX + col.Width - style.Padding,
                baseline,
                carry.AmountAfterRows(rowsSoFar),
                style.Font.Bold,
                style.Size,
                Tag.Value("carry_over"),
                align: Align.Right
            );
            Y += h;
            NoteHardCase("carry_over");
        }

        Header();
        var carryH = carry is null ? 0 : lh + (2 * style.Padding);
        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var cellLines = new List<string>[columns.Count];
            var cellSizes = new double[columns.Count];
            var maxLines = 1;
            for (var c = 0; c < columns.Count; c++)
            {
                var cell = row[c];
                var font = cell.Font ?? style.Font;
                var available = columns[c].Width - (2 * style.Padding);
                cellSizes[c] = style.Size;
                if (columns[c].Wrap)
                {
                    cellLines[c] = Wrap(cell.Text, font, style.Size, available);
                }
                else
                {
                    // A cell that does not wrap must still stay inside its column: shrink
                    // the text a little, or wrap it if shrinking would make it too small.
                    var text = Normalize(cell.Text);
                    var width = Measure(text, font, style.Size);
                    if (width <= available)
                    {
                        cellLines[c] = [text];
                    }
                    else if (style.Size * available / width >= 0.75 * style.Size)
                    {
                        cellSizes[c] = Math.Floor(style.Size * available / width * 10) / 10;
                        cellLines[c] = [text];
                    }
                    else
                    {
                        cellLines[c] = Wrap(text, font, style.Size, available);
                    }
                }

                maxLines = Math.Max(maxLines, cellLines[c].Count);
            }

            var rowH = (maxLines * lh) + (2 * style.Padding);
            if (Y + rowH > Bottom - FooterReserve - carryH)
            {
                if (carry is not null && r > 0)
                {
                    CarryRow(r);
                }

                NewPage();
                breaks++;
                Header();
                if (carry is not null && r > 0)
                {
                    CarryRow(r);
                }
            }

            if (style.ZebraFill is { } zebra && r % 2 == 1)
            {
                Rect(left, Y, totalW, rowH, zebra);
            }

            var cx = left;
            for (var c = 0; c < columns.Count; c++)
            {
                var col = columns[c];
                var cell = row[c];
                var font = cell.Font ?? style.Font;
                for (var l = 0; l < cellLines[c].Count; l++)
                {
                    var baseline = Y + style.Padding + (l * lh) + Ascent(font, style.Size);
                    var tx = col.Align switch
                    {
                        Align.Right => cx + col.Width - style.Padding,
                        Align.Center => cx + (col.Width / 2),
                        _ => cx + style.Padding,
                    };
                    Text(
                        tx,
                        baseline,
                        cellLines[c][l],
                        font,
                        cellSizes[c],
                        cell.Tag,
                        align: col.Align
                    );
                }

                if (style.Grid)
                {
                    LineSegment(cx, Y, cx, Y + rowH, 0.3, style.RuleColor ?? "#999999");
                }

                cx += col.Width;
            }

            if (style.Grid)
            {
                LineSegment(cx, Y, cx, Y + rowH, 0.3, style.RuleColor ?? "#999999");
            }

            Y += rowH;
            if (style.Grid || style.ZebraFill is null)
            {
                if (style.RuleColor is { } rc)
                {
                    Rule(Y, left, left + totalW, 0.3, rc);
                }
            }
        }

        return breaks;
    }

    /// <summary>A procedural vector logo with optional initials (role <c>logo</c>).</summary>
    public void Logo(
        double x,
        double y,
        double size,
        string kind,
        int seed,
        string color,
        string initials,
        FontRef font,
        string initialsColor = "#ffffff"
    )
    {
        var rng = Rng.For((ulong)seed, "logo");
        switch (kind)
        {
            case "circle_initials":
                Circle(x + (size / 2), y + (size / 2), size / 2, color);
                Text(
                    x + (size / 2),
                    y + (size / 2) + (Ascent(font.Bold, size * 0.38) / 2.6),
                    initials,
                    font.Bold,
                    size * 0.38,
                    Tag.Logo,
                    initialsColor,
                    Align.Center
                );
                break;
            case "square_initials":
                Rect(x, y, size, size, color);
                Text(
                    x + (size / 2),
                    y + (size / 2) + (Ascent(font.Bold, size * 0.38) / 2.6),
                    initials,
                    font.Bold,
                    size * 0.38,
                    Tag.Logo,
                    initialsColor,
                    Align.Center
                );
                break;
            case "bars":
            {
                var n = rng.Between(3, 6);
                var bw = size / ((2 * n) - 1);
                for (var i = 0; i < n; i++)
                {
                    var h = size * rng.Uniform(0.35, 1.0);
                    Rect(x + (2 * i * bw), y + size - h, bw, h, color);
                }

                break;
            }

            case "wave":
            {
                var pts = new List<(double, double)>();
                var phase = rng.Uniform(0, 3);
                var amp = size * rng.Uniform(0.15, 0.3);
                for (var i = 0; i <= 24; i++)
                {
                    var t = i / 24.0;
                    pts.Add(
                        (
                            x + (t * size * 1.6),
                            y + (size / 2) + (amp * DetMath.Sin(phase + (t * 2 * Math.PI * 1.5)))
                        )
                    );
                }

                Polyline(pts, Math.Max(1.2, size * 0.08), color);
                break;
            }

            default:
                break;
        }
    }

    /// <summary>Add page footers once the page count is known.</summary>
    public void Footer(
        Func<int, int, IReadOnlyList<Seg>> textForPage,
        FontRef font,
        double size,
        string color = "#555555",
        Align align = Align.Center
    )
    {
        var total = _pages.Count;
        for (var p = 1; p <= total; p++)
        {
            var segs = textForPage(p, total);
            var text = string.Join(" ", segs.Select(s => s.Text));
            var baseline = _pages[p - 1].Height - MarginBottom + Ascent(font, size) + 2;
            var w = Measure(text, font, size);
            var x = align switch
            {
                Align.Right => _pages[p - 1].Width - MarginRight - w,
                Align.Left => MarginLeft,
                _ => (_pages[p - 1].Width - w) / 2,
            };
            var space = Measure(" ", font, size);
            foreach (var s in segs)
            {
                x += Text(x, baseline, s.Text, font, size, s.Tag, color, page: p) + space;
            }
        }
    }

    /// <summary>
    /// Add the synthetic marker to every page of a layout. Its position, size and colour come
    /// from the same distribution for every document class.
    /// </summary>
    public static Layout WithSyntheticMarker(Layout layout, FontRegistry fonts, Rng rng)
    {
        var font = new FontRef("dejavu_sans");
        var ops = layout.Ops.ToList();
        for (var p = 1; p <= layout.Pages.Count; p++)
        {
            var page = layout.Pages[p - 1];
            var size = rng.Uniform(5.5, 7.0);
            var color = rng.Pick(["#9a9a9a", "#b0b0b0", "#8c8c8c"]);
            const string text = "MUSTER · SYNTHETISCH";
            var w = fonts.Measure(text, font, size);
            var corner = rng.NextInt(4);
            var dx = rng.Uniform(10, 24);
            var x = corner % 2 == 0 ? dx : page.Width - dx - w;
            var (ascent, descent) = fonts.Metrics(font);
            var baseline = corner < 2 ? 3 + (ascent * size) : page.Height - 3 - (descent * size);
            // One operation per word: each word then starts at exactly the measured x in
            // the PDF as in the annotation (a whole line drifted by up to 0.5 pt at this size).
            var start = 0;
            foreach (var word in text.Split(' '))
            {
                var wx = x + fonts.Measure(text[..start], font, size);
                ops.Add(new TextOp(p, wx, baseline, word, font, size, color, Tag.Marker));
                start += word.Length + 1;
            }
        }

        return layout with
        {
            Ops = ops,
        };
    }

    /// <summary>Build, cutting a single page to the used height (thermal receipts, small forms).</summary>
    public Layout BuildTrimmed(double minHeight = 120)
    {
        if (_pages.Count == 1)
        {
            var height = Math.Max(minHeight, Y + MarginBottom);
            if (height < _pages[0].Height)
            {
                _pages[0] = _pages[0] with { Height = Math.Round(height, 2) };
            }
        }

        return Build();
    }

    public Layout Build() => new(_pages.ToList(), _ops.ToList(), _hardCases.ToList());

    /// <summary>Collapse whitespace to single normal spaces.</summary>
    public static string Normalize(string text)
    {
        if (text.Length == 0)
        {
            return text;
        }

        var parts = text.Split(
            [' ', '\t', '\n', '\r', '\u00a0'],
            StringSplitOptions.RemoveEmptyEntries
        );
        return string.Join(' ', parts);
    }
}

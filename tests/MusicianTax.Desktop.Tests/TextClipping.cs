using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;

namespace MusicianTax.Desktop.Tests;

/// <summary>How a text does not fit.</summary>
internal enum ClipKind
{
    /// <summary>Cut off: wider or taller than its box, or than a box around it.</summary>
    Clipped,

    /// <summary>Shortened with an ellipsis, without a tooltip that shows the full text.</summary>
    TrimmedWithoutTip,

    /// <summary>Shortened with an ellipsis; a tooltip shows the full text.</summary>
    TrimmedWithTip,
}

/// <summary>One text that does not fit, in window (or drop-down) coordinates.</summary>
internal sealed record ClipFinding(ClipKind Kind, string Element, string Text, string Detail);

/// <summary>
/// Finds texts that do not fit after layout: a text block whose text is wider (unwrapped) or
/// taller (wrapped) than its box, or whose text lies partly outside the box of a parent
/// (a column, a card, the window), shortened texts and whether a tooltip shows them in full.
/// Inside a scrolling parent, its scroll direction is not checked.
/// </summary>
internal static class TextClipping
{
    private const double Tolerance = 1.0;

    public static List<ClipFinding> Find(Visual root)
    {
        var findings = new List<ClipFinding>();
        foreach (var block in root.GetVisualDescendants().OfType<TextBlock>())
        {
            if (Check(block, root) is { } finding)
            {
                findings.Add(finding);
            }
        }

        return findings;
    }

    private static string TextOf(TextBlock block)
    {
        if (!string.IsNullOrEmpty(block.Text))
        {
            return block.Text;
        }

        return block.Inlines is { } inlines
            ? string.Concat(inlines.OfType<Run>().Select(r => r.Text))
            : "";
    }

    private static ClipFinding? Check(TextBlock block, Visual root)
    {
        var text = TextOf(block);
        if (
            string.IsNullOrWhiteSpace(text)
            || !block.IsEffectivelyVisible
            || block.Bounds.Width <= 0
            || block.Bounds.Height <= 0
        )
        {
            return null;
        }

        var layout = block.TextLayout;
        var lines = layout.TextLines;
        if (lines.Count == 0)
        {
            return null;
        }

        var padding = block.Padding;
        if (lines.Any(l => l.HasCollapsed))
        {
            return HasTip(block, root)
                ? new ClipFinding(ClipKind.TrimmedWithTip, Name(block), text, "ellipsis")
                : new ClipFinding(ClipKind.TrimmedWithoutTip, Name(block), text, "ellipsis");
        }

        // The text's own extent in the block.
        var left = padding.Left + lines.Min(l => l.Start);
        var right = padding.Left + lines.Max(l => l.Start + l.Width);
        var top = padding.Top;
        var bottom = padding.Top + layout.Height;
        var box = new Rect(block.Bounds.Size);
        if (left < -Tolerance || right > box.Width + Tolerance || bottom > box.Height + Tolerance)
        {
            return new ClipFinding(
                ClipKind.Clipped,
                Name(block),
                text,
                $"needs {right - left:0}×{bottom - top:0}, has {box.Width:0}×{box.Height:0}"
            );
        }

        // The extent in the root, checked against every parent's box up to the root.
        var extent = new Rect(new Point(left, top), new Point(right, bottom));
        var rect = Transform(extent, block, root);
        if (rect is null)
        {
            return null;
        }

        // A scrolling parent lets its content be larger than itself in its scroll direction,
        // and positions it freely there (virtualizing lists): that direction is not checked.
        bool scrollX = false,
            scrollY = false;
        foreach (var presenter in block.GetVisualAncestors().OfType<ScrollContentPresenter>())
        {
            var viewer = presenter.FindAncestorOfType<ScrollViewer>();
            scrollX |= viewer?.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled;
            scrollY |= viewer?.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled;
        }

        var text0 = rect.Value;
        foreach (var parent in block.GetVisualAncestors())
        {
            if (Transform(new Rect(parent.Bounds.Size), parent, root) is not { } r)
            {
                continue;
            }

            var outside =
                (!scrollX && (text0.Left < r.Left - Tolerance || text0.Right > r.Right + Tolerance))
                || (
                    !scrollY
                    && (text0.Top < r.Top - Tolerance || text0.Bottom > r.Bottom + Tolerance)
                );
            if (outside)
            {
                return new ClipFinding(
                    ClipKind.Clipped,
                    Name(block),
                    text,
                    $"text {text0.Left:0},{text0.Top:0}–{text0.Right:0},{text0.Bottom:0} outside {Name(parent)} {r.Left:0},{r.Top:0}–{r.Right:0},{r.Bottom:0}"
                );
            }

            if (ReferenceEquals(parent, root))
            {
                break;
            }
        }

        return null;
    }

    private static Rect? Transform(Rect rect, Visual from, Visual to)
    {
        if (from.TransformToVisual(to) is not { } matrix)
        {
            return null;
        }

        var a = rect.TopLeft.Transform(matrix);
        var b = rect.BottomRight.Transform(matrix);
        return new Rect(
            new Point(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y)),
            new Point(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y))
        );
    }

    /// <summary>A tooltip on the block or a parent up to the root (an item row, a button).</summary>
    private static bool HasTip(TextBlock block, Visual root)
    {
        for (Visual? v = block; v is not null; v = v.GetVisualParent())
        {
            if (
                v is Control c
                && ToolTip.GetTip(c) is { } tip
                && !(tip is string s && s.Length == 0)
            )
            {
                return true;
            }

            if (ReferenceEquals(v, root))
            {
                break;
            }
        }

        return false;
    }

    /// <summary>The block and its named parents, nearest first: "TextBlock &lt; ComboBox#ClassBox &lt; …".</summary>
    public static string Name(Visual visual)
    {
        var parts = new List<string> { Describe(visual) };
        foreach (var parent in visual.GetVisualAncestors())
        {
            if (
                parent is Control { Name: { Length: > 0 } name }
                && !name.StartsWith("PART_", StringComparison.Ordinal)
            )
            {
                parts.Add(parent.GetType().Name + "#" + name);
                if (parts.Count >= 3)
                {
                    break;
                }
            }
        }

        return string.Join(" < ", parts);
    }

    private static string Describe(Visual visual) =>
        visual is Control { Name: { Length: > 0 } name }
            ? visual.GetType().Name + "#" + name
            : visual.GetType().Name;
}

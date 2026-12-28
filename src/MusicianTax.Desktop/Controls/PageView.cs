using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using MusicianTax.Desktop.Services;
using MusicianTax.Desktop.ViewModels;

namespace MusicianTax.Desktop.Controls;

/// <summary>
/// Draws a page (<see cref="PageViewModel"/>) as wide as there is room, with the boxes of the
/// extracted values on top; the selected field's box is drawn stronger.
/// </summary>
public sealed class PageView : Control
{
    // Immutable: a mutable brush or pen belongs to the thread that first used it.
    private static readonly IPen Edge = new ImmutablePen(
        new ImmutableSolidColorBrush(Color.FromArgb(0x40, 0, 0, 0)),
        1
    );

    private static readonly IBrush ValueFill = new ImmutableSolidColorBrush(
        Color.FromArgb(0x38, 0xF2, 0xB8, 0x2E)
    );

    private static readonly IPen ValueEdge = new ImmutablePen(
        new ImmutableSolidColorBrush(Color.FromArgb(0x90, 0xD9, 0x96, 0x0B)),
        1
    );

    private static readonly IBrush CurrentFill = new ImmutableSolidColorBrush(
        Color.FromArgb(0x40, 0x1F, 0x6F, 0xEB)
    );

    private static readonly IPen CurrentEdge = new ImmutablePen(
        new ImmutableSolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xEB)),
        2
    );

    private PageViewModel? _page;
    private WriteableBitmap? _bitmap;

    private PageViewModel? Page => DataContext as PageViewModel;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_page is not null)
        {
            _page.PropertyChanged -= OnPageChanged;
        }

        _page = Page;
        _bitmap?.Dispose();
        _bitmap = _page is null ? null : ToBitmap(_page.Image);
        if (_page is not null)
        {
            _page.PropertyChanged += OnPageChanged;
        }

        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_page is not null)
        {
            _page.PropertyChanged -= OnPageChanged;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_page is not null)
        {
            _page.PropertyChanged -= OnPageChanged;
            _page.PropertyChanged += OnPageChanged;
        }
    }

    private void OnPageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) =>
        InvalidateVisual();

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Page is not { } page)
        {
            return default;
        }

        var width = double.IsInfinity(availableSize.Width) ? page.Image.Width : availableSize.Width;
        return new Size(width, width * page.Image.Height / page.Image.Width);
    }

    public override void Render(DrawingContext context)
    {
        if (Page is not { } page)
        {
            return;
        }

        var bounds = new Rect(Bounds.Size);
        context.DrawRectangle(Brushes.White, Edge, bounds);
        if (_bitmap is not null)
        {
            context.DrawImage(_bitmap, new Rect(_bitmap.Size), bounds);
        }

        foreach (var h in page.Highlights)
        {
            var rect = new Rect(
                (h.Box.X0 * bounds.Width) - 2,
                (h.Box.Y0 * bounds.Height) - 2,
                (h.Box.Width * bounds.Width) + 4,
                (h.Box.Height * bounds.Height) + 4
            );
            context.DrawRectangle(
                h.Current ? CurrentFill : ValueFill,
                h.Current ? CurrentEdge : ValueEdge,
                rect,
                2,
                2
            );
        }
    }

    private static WriteableBitmap ToBitmap(PageImage image)
    {
        var bitmap = new WriteableBitmap(
            new PixelSize(image.Width, image.Height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul
        );
        using var buffer = bitmap.Lock();
        var stride = image.Width * 4;
        for (var row = 0; row < image.Height; row++)
        {
            Marshal.Copy(
                image.Bgra,
                row * stride,
                buffer.Address + (row * buffer.RowBytes),
                stride
            );
        }

        return bitmap;
    }
}

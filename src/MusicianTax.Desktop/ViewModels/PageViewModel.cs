using CommunityToolkit.Mvvm.ComponentModel;
using MusicianTax.Desktop.Services;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>Where a field's value is shown on a page; <c>Current</c> marks the selected field.</summary>
public sealed record Highlight(BBox Box, bool Current);

/// <summary>One drawn page of the document under review, with the boxes of the extracted values.</summary>
public sealed partial class PageViewModel(int index, PageImage image) : ViewModelBase
{
    [ObservableProperty]
    private IReadOnlyList<Highlight> _highlights = [];

    /// <summary>1-based.</summary>
    public int Index { get; } = index;

    public PageImage Image { get; } = image;
}

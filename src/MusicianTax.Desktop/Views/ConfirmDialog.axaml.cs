using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using MusicianTax.Desktop.Localization;

namespace MusicianTax.Desktop.Views;

/// <summary>
/// Asks before an action that replaces something (<see cref="Services.Confirmation"/>);
/// closes with true only on the confirm button.
/// </summary>
public sealed partial class ConfirmDialog : Window
{
    public ConfirmDialog()
    {
        InitializeComponent();
        FlowDirection = Localizer.Current.Language.Format.IsRightToLeft
            ? FlowDirection.RightToLeft
            : FlowDirection.LeftToRight;
    }

    private void OnConfirm(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}

using Avalonia.Controls;
using MusicianTax.Desktop.ViewModels;

namespace MusicianTax.Desktop.Views;

public sealed partial class ReviewView : UserControl
{
    public ReviewView()
    {
        InitializeComponent();
        // Focusing a field's text box selects the field, which marks its value on the page.
        FieldList.AddHandler(GotFocusEvent, (_, e) =>
        {
            if (
                DataContext is ReviewViewModel review
                && e.Source is Control { DataContext: FieldViewModel field }
            )
            {
                review.SelectedField = field;
            }
        });
    }
}

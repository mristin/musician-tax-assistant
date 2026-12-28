using CommunityToolkit.Mvvm.ComponentModel;
using MusicianTax.Desktop.Localization;

namespace MusicianTax.Desktop.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    /// <summary>The texts of the current interface language.</summary>
    protected static Texts T => Localizer.Current.T;

    /// <summary>Fills the placeholders of a text.</summary>
    protected static string F(string text, params object?[] args) => Localizer.Format(text, args);

    /// <summary>The plural form for <paramref name="count"/>, filled with it and <paramref name="args"/>.</summary>
    protected static string P(PluralText text, long count, params object?[] args) =>
        Localizer.Plural(text, count, args);
}

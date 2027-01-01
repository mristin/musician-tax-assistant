using Avalonia;
using Avalonia.Data;

namespace MusicianTax.Desktop.Localization;

/// <summary>
/// <c>{l:Tr Key}</c> in AXAML: the text <c>Key</c> of <see cref="Texts"/> in the current
/// language, updated when the language changes. An unknown key fails when the view loads
/// (and in the tests, which also check that every key is used).
/// </summary>
public sealed class TrExtension(string key)
{
    public string Key { get; } = key;

    public BindingBase ProvideValue(IServiceProvider serviceProvider) =>
        Localizer.Current.Observe(Key).ToBinding();
}

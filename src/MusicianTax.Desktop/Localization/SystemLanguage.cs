using System.Runtime.InteropServices;

namespace MusicianTax.Desktop.Localization;

/// <summary>
/// The operating system's language, read without ICU (the product runs with invariant
/// globalization, so <c>CultureInfo.CurrentUICulture</c> is always invariant): the user's UI
/// language on Windows, the locale variables elsewhere. German when it cannot be told.
/// </summary>
public static class SystemLanguage
{
    /// <summary>The variables that name the language of messages, strongest first (as gettext reads them).</summary>
    public static readonly IReadOnlyList<string> Variables =
    [
        "LANGUAGE",
        "LC_ALL",
        "LC_MESSAGES",
        "LANG",
    ];

    public static UiLanguage Detect() =>
        Detect(
            Environment.GetEnvironmentVariable,
            OperatingSystem.IsWindows() ? WindowsUiLanguage() : null
        );

    /// <summary>Primary language IDs of Windows (the low ten bits of a LANGID) by language code.</summary>
    private static readonly Dictionary<int, string> WindowsPrimary = new()
    {
        [0x01] = "ar",
        [0x04] = "zh",
        [0x07] = "de",
        [0x09] = "en",
        [0x0A] = "es",
        [0x0C] = "fr",
        [0x10] = "it",
        [0x11] = "ja",
        [0x12] = "ko",
        [0x15] = "pl",
        [0x19] = "ru",
        [0x1A] = "hbs", // Croatian, Serbian and Bosnian share it.
        [0x1F] = "tr",
        [0x39] = "hi",
    };

    /// <summary>
    /// The language from a Windows language ID or else from the first locale variable that is
    /// set, if the application has it; German otherwise.
    /// </summary>
    public static UiLanguage Detect(Func<string, string?> environment, int? windowsLanguageId)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (windowsLanguageId is { } id)
        {
            return WindowsPrimary.TryGetValue(id & 0x3FF, out var code)
                ? UiLanguages.Get(code) ?? UiLanguages.German
                : UiLanguages.German;
        }

        foreach (var name in Variables)
        {
            var value = environment(name);
            if (
                string.IsNullOrWhiteSpace(value)
                || value is "C" or "POSIX"
                || value.StartsWith("C.", StringComparison.Ordinal)
            )
            {
                continue;
            }

            // LANGUAGE may list several, e.g. "de_AT:de:en".
            return UiLanguages.Parse(value.Split(':')[0]) ?? UiLanguages.German;
        }

        return UiLanguages.German;
    }

    private static int? WindowsUiLanguage()
    {
        try
        {
            return GetUserDefaultUILanguage();
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return null;
        }
    }

    // A blittable call without marshalling; DllImport needs no unsafe code (LibraryImport would).
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern ushort GetUserDefaultUILanguage();
}

using System.Text.Json;
using System.Text.Json.Serialization;
using MusicianTax.Desktop.Localization;

namespace MusicianTax.Desktop.Services;

/// <summary>The per-user settings: only the interface language, never document data.</summary>
public sealed record UserSettings
{
    /// <summary>The language code (<c>de</c>, <c>en</c>, …); null until the user has chosen.</summary>
    [JsonPropertyName("language")]
    public string? Language { get; init; }
}

/// <summary>
/// Reads and writes <see cref="UserSettings"/> as JSON in one file, by default
/// <c>MusicianTaxAssistant/settings.json</c> in the user's local application data folder.
/// Writes go to a temporary file next to it that is then renamed over it, so the file is
/// never half-written. A missing or unreadable file means "nothing chosen yet".
/// </summary>
public sealed class SettingsStore(string path)
{
    public const string FolderName = "MusicianTaxAssistant";

    public const string FileName = "settings.json";

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string Path { get; } = System.IO.Path.GetFullPath(path);

    /// <summary>
    /// <c>%LOCALAPPDATA%\MusicianTaxAssistant\settings.json</c> on Windows,
    /// <c>~/.local/share/MusicianTaxAssistant/settings.json</c> on Linux (or
    /// <c>$XDG_DATA_HOME</c>), <c>~/Library/Application Support/MusicianTaxAssistant/settings.json</c>
    /// on macOS.
    /// </summary>
    public static string DefaultPath() =>
        System.IO.Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify
            ),
            FolderName,
            FileName
        );

    public UserSettings Load()
    {
        try
        {
            return File.Exists(Path)
                ? JsonSerializer.Deserialize<UserSettings>(File.ReadAllBytes(Path), Options)
                    ?? new UserSettings()
                : new UserSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new UserSettings();
        }
    }

    /// <summary>The saved language, or null if none was chosen (or the file is unreadable).</summary>
    public UiLanguage? LoadLanguage() => Load().Language is { } code ? UiLanguages.Get(code) : null;

    public void Save(UserSettings settings)
    {
        var dir = System.IO.Path.GetDirectoryName(Path)!;
        Directory.CreateDirectory(dir);
        var tmp = $"{Path}.{Environment.ProcessId}.tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(fs, settings, Options);
                fs.Flush(true);
            }

            File.Move(tmp, Path, overwrite: true);
        }
        catch
        {
            if (File.Exists(tmp))
            {
                File.Delete(tmp);
            }

            throw;
        }
    }

    public void SaveLanguage(UiLanguage language) =>
        Save(
            Load() with
            {
                Language = language?.Code ?? throw new ArgumentNullException(nameof(language)),
            }
        );
}

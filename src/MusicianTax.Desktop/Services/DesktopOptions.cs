using MusicianTax.Archive;

namespace MusicianTax.Desktop.Services;

/// <summary>Where the application finds its models and tax mapping, and what it opens first.</summary>
public sealed record DesktopOptions
{
    /// <summary>The models; null when none were found (the application then says so).</summary>
    public ModelPaths? Models { get; init; }

    /// <summary>The tax mapping (<c>mappings/de/euer-2026.json</c>); null when not found.</summary>
    public string? MappingFile { get; init; }

    /// <summary>An archive to open at start, or null.</summary>
    public string? Archive { get; init; }

    /// <summary>The per-user settings file; null for the default (<see cref="SettingsStore.DefaultPath"/>).</summary>
    public string? SettingsFile { get; init; }

    public const string MappingRelative = "mappings/de/euer-2026.json";

    /// <summary>
    /// Reads <c>[--models &lt;dir&gt;] [--mapping &lt;file&gt;] [--settings &lt;file&gt;] [--no-ocr] [archive]</c>;
    /// models and mapping are otherwise searched next to the application and above the
    /// working directory (a checkout of the repository).
    /// </summary>
    public static DesktopOptions Parse(IReadOnlyList<string> args, params string[] searchFrom)
    {
        ArgumentNullException.ThrowIfNull(args);
        string? models = null,
            mapping = null,
            settings = null,
            archive = null;
        var noOcr = false;
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--models" when i + 1 < args.Count:
                    models = args[++i];
                    break;
                case "--mapping" when i + 1 < args.Count:
                    mapping = args[++i];
                    break;
                case "--settings" when i + 1 < args.Count:
                    settings = args[++i];
                    break;
                case "--no-ocr":
                    noOcr = true;
                    break;
                default:
                    if (!args[i].StartsWith("--", StringComparison.Ordinal))
                    {
                        archive = args[i];
                    }

                    break;
            }
        }

        models ??= ModelPaths.FindModelsDir(searchFrom);
        mapping ??= models is null
            ? null
            : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(models))!, MappingRelative);
        return new DesktopOptions
        {
            Models = models is null ? null : new ModelPaths { ModelsDir = models, NoOcr = noOcr },
            MappingFile = mapping is not null && File.Exists(mapping) ? mapping : null,
            Archive = archive,
            SettingsFile = settings,
        };
    }
}

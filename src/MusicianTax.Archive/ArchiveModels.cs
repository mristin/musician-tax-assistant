using MusicianTax.Classification;
using MusicianTax.Extraction;
using MusicianTax.Ingestion;
using MusicianTax.Ingestion.Ocr;
using MusicianTax.Reconciliation;
using MusicianTax.Schema;
using MusicianTax.Uncertainty;

namespace MusicianTax.Archive;

/// <summary>Where the models of an archive session come from; null entries use the default under the models directory.</summary>
public sealed record ModelPaths
{
    /// <summary>The directory that holds <c>doc-classifier/</c>, <c>field-extractor/</c>, … .</summary>
    public required string ModelsDir { get; init; }

    public string? ClassifierDir { get; init; }

    public string? ExtractorDir { get; init; }

    public string? CalibrationDir { get; init; }

    public string? ReconcilerDir { get; init; }

    /// <summary>The OCR model directory; null uses <c>ppocr-v5-latin</c>.</summary>
    public string? OcrDir { get; init; }

    /// <summary>Load no OCR engine (scanned pages then have no words).</summary>
    public bool NoOcr { get; init; }

    public string Classifier => ClassifierDir ?? Path.Combine(ModelsDir, "doc-classifier");

    public string Extractor => ExtractorDir ?? Path.Combine(ModelsDir, "field-extractor");

    public string Calibration => CalibrationDir ?? Path.Combine(ModelsDir, "calibration");

    public string Reconciler => ReconcilerDir ?? Path.Combine(ModelsDir, "reconciler");

    public string Ocr => OcrDir ?? Path.Combine(ModelsDir, "ppocr-v5-latin");

    /// <summary>The tax mapping next to the models (<c>../mappings/de/euer-2026.json</c>), whether or not it exists.</summary>
    public static string MappingNextTo(string modelsDir) =>
        Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(Path.TrimEndingDirectorySeparator(modelsDir)))!,
            "mappings",
            "de",
            "euer-2026.json"
        );

    /// <summary>
    /// Where a packaged application keeps its data (dev/publish.py): the application
    /// directory and, in a macOS bundle, <c>Contents/Resources</c> next to
    /// <c>Contents/MacOS</c>; then <paramref name="more"/> (e.g. the working directory).
    /// </summary>
    public static string[] ApplicationSearchDirs(params string[] more) =>
        [
            AppContext.BaseDirectory,
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources")),
            .. more,
        ];

    /// <summary>
    /// The first <c>models</c> directory with a classifier at or above one of the start
    /// directories (the application directory, then the working directory), or null. On the way
    /// up, <c>Resources/models</c> counts as well, so that a macOS bundle finds its own models
    /// (from <c>Contents/MacOS</c>) before any in the folders around it.
    /// </summary>
    public static string? FindModelsDir(params string[] startDirs)
    {
        foreach (var start in startDirs)
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                string[] candidates =
                [
                    Path.Combine(dir.FullName, "models"),
                    Path.Combine(dir.FullName, "Resources", "models"),
                ];
                foreach (var candidate in candidates)
                {
                    if (File.Exists(Path.Combine(candidate, "doc-classifier", "model.json")))
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }
}

/// <summary>
/// The models one archive session uses (DESIGN.md §7.10): classifier, extractor, the
/// calibration (dropped when it was fitted for other model versions), the reconciler (null
/// when not shipped) and the OCR engine. Shared by the CLI and the desktop application.
/// </summary>
public sealed class ArchiveModels : IDisposable
{
    private readonly PaddleOcrEngine? _ocr;

    private ArchiveModels(
        ClassifierModel classifier,
        ExtractorModel extractor,
        CalibrationModel? calibration,
        ReconcilerModel? reconciler,
        PaddleOcrEngine? ocr,
        IngestionOptions ingestion
    )
    {
        Classifier = classifier;
        Extractor = extractor;
        Calibration = calibration;
        Reconciler = reconciler;
        _ocr = ocr;
        Ingestion = ingestion;
    }

    public ClassifierModel Classifier { get; }

    public ExtractorModel Extractor { get; }

    /// <summary>Null when missing or fitted for other model versions.</summary>
    public CalibrationModel? Calibration { get; }

    /// <summary>Null when the reconciler model is missing.</summary>
    public ReconcilerModel? Reconciler { get; }

    public IngestionOptions Ingestion { get; }

    /// <summary>Loads the models. <paramref name="ingestion"/>, when given, replaces the default OCR setup.</summary>
    public static ArchiveModels Load(ModelPaths paths, IngestionOptions? ingestion = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var classifier = ClassifierModel.Load(paths.Classifier, useFusion: true);
        ExtractorModel? extractor = null;
        PaddleOcrEngine? ocr = null;
        try
        {
            extractor = ExtractorModel.Load(paths.Extractor);
            var calibrationFile = Path.Combine(paths.Calibration, "model.json");
            var calibration = File.Exists(calibrationFile)
                ? Json.Read<CalibrationModel>(calibrationFile)
                : null;
            if (
                calibration is not null
                && (
                    calibration.ClassifierVersion != classifier.Spec.ModelVersion
                    || calibration.ExtractorVersion != extractor.Spec.ModelVersion
                )
            )
            {
                calibration = null;
            }

            var reconcilerFile = Path.Combine(paths.Reconciler, "model.json");
            var reconciler = File.Exists(reconcilerFile)
                ? Json.Read<ReconcilerModel>(reconcilerFile)
                : null;
            if (ingestion is null)
            {
                ocr = paths.NoOcr ? null : PaddleOcrEngine.Load(paths.Ocr);
                ingestion = new IngestionOptions { Ocr = ocr };
            }

            return new ArchiveModels(
                classifier,
                extractor,
                calibration,
                reconciler,
                ocr,
                ingestion
            );
        }
        catch
        {
            ocr?.Dispose();
            extractor?.Dispose();
            classifier.Dispose();
            throw;
        }
    }

    /// <summary>The user profile of an archive (<c>profile.json</c>), or null.</summary>
    public static UserProfile? Profile(ArchiveStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        return ProfileEditing.Read(store.Root);
    }

    /// <summary>The service for <paramref name="store"/> with these models and the archive's profile.</summary>
    public ArchiveService Service(ArchiveStore store) =>
        new(store, Classifier, Extractor, Calibration, Ingestion, Profile(store));

    public void Dispose()
    {
        _ocr?.Dispose();
        Extractor.Dispose();
        Classifier.Dispose();
    }
}

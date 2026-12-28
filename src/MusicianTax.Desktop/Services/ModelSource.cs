using MusicianTax.Archive;
using MusicianTax.Desktop.Localization;

namespace MusicianTax.Desktop.Services;

/// <summary>Loads the models once, on a worker thread, the first time they are needed.</summary>
public sealed class ModelSource(ModelPaths? paths) : IDisposable
{
    private readonly Lock _lock = new();
    private Task<ArchiveModels>? _loading;

    /// <summary>Whether models were found at all.</summary>
    public bool Available => paths is not null;

    public Task<ArchiveModels> GetAsync()
    {
        lock (_lock)
        {
            return _loading ??= paths is null
                ? Task.FromException<ArchiveModels>(
                    new InvalidOperationException(Localizer.Current.T.ErrorNoModels)
                )
                : Task.Run(() => ArchiveModels.Load(paths));
        }
    }

    public void Dispose()
    {
        Task<ArchiveModels>? loading;
        lock (_lock)
        {
            loading = _loading;
        }

        if (loading is { IsCompletedSuccessfully: true })
        {
            loading.Result.Dispose();
        }
    }
}

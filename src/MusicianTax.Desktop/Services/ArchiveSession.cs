using MusicianTax.Archive;

namespace MusicianTax.Desktop.Services;

/// <summary>
/// An open archive: its store and the <see cref="ArchiveService"/> on it. Every call runs on
/// a worker thread, one at a time (SQLite connection, PDFium and OCR are not used
/// concurrently), so the window stays responsive during a long import.
/// </summary>
public sealed class ArchiveSession : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    private ArchiveSession(ArchiveStore store, ArchiveModels models)
    {
        Store = store;
        Models = models;
        Service = models.Service(store);
    }

    public ArchiveStore Store { get; }

    public ArchiveService Service { get; }

    /// <summary>Shared with other sessions; not owned.</summary>
    public ArchiveModels Models { get; }

    public string Root => Store.Root;

    /// <summary>Opens (or creates) the archive in <paramref name="root"/>.</summary>
    public static ArchiveSession Open(string root, ArchiveModels models) =>
        new(ArchiveStore.Open(root), models);

    /// <summary>Runs <paramref name="work"/> on a worker thread after every earlier call has finished.</summary>
    public Task<T> Run<T>(Func<ArchiveSession, T> work) =>
        Task.Run(async () =>
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                return work(this);
            }
            finally
            {
                _gate.Release();
            }
        });

    public Task Run(Action<ArchiveSession> work) =>
        Run(s =>
        {
            work(s);
            return true;
        });

    public void Dispose()
    {
        _gate.Wait();
        Store.Dispose();
        _gate.Dispose();
    }
}

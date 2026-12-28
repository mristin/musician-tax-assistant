using MusicianTax.Archive;
using MusicianTax.Desktop.Services;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>What the pages of the main window share: the open archive and how work is run.</summary>
public interface IWorkspace
{
    /// <summary>The open archive, or null.</summary>
    ArchiveSession? Session { get; }

    /// <summary>
    /// Runs <paramref name="work"/> with the busy indicator showing <paramref name="busyText"/>;
    /// an error ends up in the status line. Returns false if there is no archive or it failed.
    /// </summary>
    Task<bool> RunAsync(string busyText, Func<ArchiveSession, Task> work);

    /// <summary>Reads the documents again and refreshes every page; selects <paramref name="select"/> in the queue.</summary>
    Task ReloadAsync(long? select = null);

    /// <summary>Shows a message in the status line; it is built again when the language changes.</summary>
    void Report(Func<string> message);

    /// <summary>The documents as last read.</summary>
    IReadOnlyList<DocumentRow> Documents { get; }

    IDialogService Dialogs { get; }
}

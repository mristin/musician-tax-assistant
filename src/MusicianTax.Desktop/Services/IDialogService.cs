namespace MusicianTax.Desktop.Services;

/// <summary>The file and folder dialogs the view models need (replaced in tests).</summary>
public interface IDialogService
{
    /// <summary>A folder for a new or existing archive, or null if cancelled.</summary>
    Task<string?> PickArchiveFolderAsync();

    /// <summary>Documents to import (PDF, XML e-invoices).</summary>
    Task<IReadOnlyList<string>> PickDocumentsAsync();

    /// <summary>
    /// A file to save; <paramref name="extensions"/> are without dots, the first is the default.
    /// Null if cancelled.
    /// </summary>
    Task<string?> PickSaveFileAsync(
        string title,
        string suggestedName,
        IReadOnlyList<string> extensions
    );
}

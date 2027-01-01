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

    /// <summary>
    /// An existing file to open, shown with <paramref name="filterName"/> for the
    /// <paramref name="extensions"/> (without dots). Null if cancelled.
    /// </summary>
    Task<string?> PickOpenFileAsync(
        string title,
        string filterName,
        IReadOnlyList<string> extensions
    );

    /// <summary>A folder (the dialog may create a new one), or null if cancelled.</summary>
    Task<string?> PickFolderAsync(string title);

    /// <summary>Asks before an action that replaces something; true only if the user confirmed.</summary>
    Task<bool> ConfirmAsync(Confirmation confirmation);
}

/// <summary>A question before a replacing action: its title, the full explanation and the two buttons.</summary>
public sealed record Confirmation(
    string Title,
    string Message,
    string ConfirmText,
    string CancelText
);

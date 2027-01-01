using Avalonia.Controls;
using Avalonia.Platform.Storage;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Views;

namespace MusicianTax.Desktop.Services;

/// <summary>The platform's file dialogs for a window.</summary>
public sealed class DialogService(TopLevel topLevel) : IDialogService
{
    public async Task<string?> PickArchiveFolderAsync()
    {
        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions
            {
                Title = Localizer.Current.T.DialogOpenArchive,
                AllowMultiple = false,
            }
        );
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    public async Task<IReadOnlyList<string>> PickDocumentsAsync()
    {
        var files = await topLevel.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = Localizer.Current.T.DialogImport,
                AllowMultiple = true,
                FileTypeFilter =
                [
                    new FilePickerFileType(Localizer.Current.T.DialogImportFilter)
                    {
                        Patterns = ["*.pdf", "*.xml"],
                    },
                    FilePickerFileTypes.All,
                ],
            }
        );
        return [.. files.Select(f => f.TryGetLocalPath()).OfType<string>()];
    }

    public async Task<string?> PickSaveFileAsync(
        string title,
        string suggestedName,
        IReadOnlyList<string> extensions
    )
    {
        ArgumentNullException.ThrowIfNull(extensions);
        var file = await topLevel.StorageProvider.SaveFilePickerAsync(
            new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = suggestedName,
                DefaultExtension = extensions[0],
                ShowOverwritePrompt = true,
                FileTypeChoices =
                [
                    .. extensions.Select(e => new FilePickerFileType(e.ToUpperInvariant())
                    {
                        Patterns = ["*." + e],
                    }),
                ],
            }
        );
        return file?.TryGetLocalPath();
    }

    public async Task<string?> PickOpenFileAsync(
        string title,
        string filterName,
        IReadOnlyList<string> extensions
    )
    {
        ArgumentNullException.ThrowIfNull(extensions);
        var files = await topLevel.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType(filterName)
                    {
                        Patterns = [.. extensions.Select(e => "*." + e)],
                    },
                    FilePickerFileTypes.All,
                ],
            }
        );
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> PickFolderAsync(string title)
    {
        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions { Title = title, AllowMultiple = false }
        );
        return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
    }

    /// <summary>A modal dialog over the window, in the direction of the interface language.</summary>
    public async Task<bool> ConfirmAsync(Confirmation confirmation)
    {
        if (topLevel is not Window owner)
        {
            return false;
        }

        var dialog = new ConfirmDialog { DataContext = confirmation };
        return await dialog.ShowDialog<bool>(owner);
    }
}

using Avalonia.Controls;
using Avalonia.Platform.Storage;
using MusicianTax.Desktop.Localization;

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
}

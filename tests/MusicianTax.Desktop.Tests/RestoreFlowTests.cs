using Avalonia.Headless;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;

namespace MusicianTax.Desktop.Tests;

/// <summary>Restore from a backup through the main window's view model, headless (S28).</summary>
public sealed class RestoreFlowTests
{
    [Fact]
    public async Task A_backup_is_restored_into_a_new_folder_and_over_the_open_archive()
    {
        using var tmp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        // The scenario returns a value: Dispatch then waits until it is done.
        await session.Dispatch(
            async () =>
            {
                var archive = Path.Combine(tmp.Path, "Archiv");
                var dialogs = new FakeDialogs { Folder = archive };
                Repo.WriteProfile(archive);
                using var main = new MainWindowViewModel(Repo.Options, Repo.Models, dialogs);
                var window = new MainWindow { DataContext = main };
                window.Show();

                // Restore needs no open archive.
                Assert.True(main.RestoreCommand.CanExecute(null));
                await main.OpenArchiveCommand.ExecuteAsync(null);
                await main.ImportFilesAsync([Repo.Pdf("doc_dv318kjvyaqbr357cez1")]);
                dialogs.SavePath = Path.Combine(tmp.Path, "backup.zip");
                await main.BackupCommand.ExecuteAsync(null);
                await main.ImportFilesAsync([Repo.Pdf("doc_g4wzn9ggsbr7y0zbwre5")]);
                Assert.Equal(2, main.Documents.Count);

                // Cancelled at the file dialog: nothing happens.
                dialogs.OpenPath = null;
                await main.RestoreCommand.ExecuteAsync(null);
                Assert.Equal(2, main.Documents.Count);

                // Into a new folder: no question, the restored archive is opened.
                dialogs.OpenPath = dialogs.SavePath;
                var copy = Path.Combine(tmp.Path, "Kopie");
                dialogs.TargetFolder = copy;
                await main.RestoreCommand.ExecuteAsync(null);
                Assert.Empty(dialogs.Confirmations);
                Assert.Equal("Kopie", main.ArchiveName);
                Assert.Single(main.Documents);
                Assert.True(File.Exists(Path.Combine(copy, "profile.json")));
                Assert.Equal(
                    $"Backup backup.zip restored and checked: 1 document in {copy}.",
                    main.Status
                );
                Assert.Equal("restored", main.Audit.Entries[0].Action); // newest first

                // Over the open archive: asked first; "no" changes nothing.
                await main.OpenAsync(archive);
                dialogs.TargetFolder = archive;
                dialogs.ConfirmAnswer = false;
                await main.RestoreCommand.ExecuteAsync(null);
                var question = Assert.Single(dialogs.Confirmations);
                Assert.Equal("Replace the archive?", question.Title);
                Assert.Equal(
                    $"The archive in {archive} (2 documents) will be replaced by the backup backup.zip (1 document). The current archive is not deleted: it is first moved aside, unchanged, as a safety copy in the same parent folder.",
                    question.Message
                );
                Assert.Equal("Restore cancelled; nothing was changed.", main.Status);
                Assert.True(main.IsArchiveOpen);
                Assert.Equal(2, main.Documents.Count);

                // "Replace": the open archive is closed, kept as a safety copy, the backup opened.
                dialogs.ConfirmAnswer = true;
                await main.RestoreCommand.ExecuteAsync(null);
                Assert.Equal("Archiv", main.ArchiveName);
                Assert.Single(main.Documents);
                var safety = Assert.Single(
                    Directory.GetDirectories(tmp.Path, "Archiv.before-restore-*")
                );
                Assert.Contains(
                    $"The previous archive is kept unchanged in {safety}.",
                    main.Status,
                    StringComparison.Ordinal
                );
                using (var old = Archive.ArchiveStore.Open(safety))
                {
                    Assert.Equal(2, old.Documents().Count);
                }

                // A file that is not a backup, and a folder with other files: refused, the archive stays open.
                dialogs.OpenPath = Repo.Pdf("doc_dv318kjvyaqbr357cez1");
                await main.RestoreCommand.ExecuteAsync(null);
                Assert.Equal(
                    "Not restored, nothing was changed: doc_dv318kjvyaqbr357cez1.pdf is not a backup of an archive.",
                    main.Status
                );
                var other = Path.Combine(tmp.Path, "Fotos");
                Directory.CreateDirectory(other);
                await File.WriteAllTextAsync(Path.Combine(other, "a.jpg"), "jpeg");
                dialogs.OpenPath = dialogs.SavePath;
                dialogs.TargetFolder = other;
                await main.RestoreCommand.ExecuteAsync(null);
                Assert.StartsWith(
                    $"Not restored, nothing was changed: {other} is neither empty nor an archive.",
                    main.Status,
                    StringComparison.Ordinal
                );
                Assert.Equal(["a.jpg"], Directory.GetFiles(other).Select(Path.GetFileName));
                Assert.True(main.IsArchiveOpen);
                Assert.Equal("Archiv", main.ArchiveName);

                // The messages follow the language.
                using (Lang.Use(UiLanguages.German))
                {
                    Assert.StartsWith(
                        "Nicht wiederhergestellt",
                        main.Status,
                        StringComparison.Ordinal
                    );
                }

                window.Close();
                return true;
            },
            CancellationToken.None
        );
    }
}

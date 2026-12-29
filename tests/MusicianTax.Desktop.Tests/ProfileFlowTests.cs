using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.Tests;

/// <summary>Creating and editing the user profile in the desktop app, headless (S30, D44).</summary>
public sealed class ProfileFlowTests
{
    [Fact]
    public async Task A_profile_is_created_checked_undone_saved_and_decides_documents_again()
    {
        using var tmp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        // The scenario returns a value: Dispatch then waits until it is done.
        var done = await session.Dispatch(
            async () =>
            {
                var dialogs = new FakeDialogs { Folder = Path.Combine(tmp.Path, "Archiv") };
                using var main = new MainWindowViewModel(Repo.Options, Repo.Models, dialogs);
                var window = new MainWindow { DataContext = main };
                window.Show();
                var profile = main.Profile;
                Assert.False(profile.IsMissing);
                await main.OpenArchiveCommand.ExecuteAsync(null);
                // An outgoing invoice, imported without a profile: income or expense unknown.
                await main.ImportFilesAsync([Repo.Pdf("doc_dv318kjvyaqbr357cez1")]);
                var id = main.Documents.Single().Id;
                Assert.Equal("unknown", main.Documents.Single().Direction);
                await main.Review.Loaded;
                Assert.Contains(
                    "No user profile: income or expense is guessed",
                    main.Review.Reasons
                );

                // The profile page offers to create one; nothing to save yet.
                main.SelectedTab = 4;
                Ui.Settle();
                Assert.True(profile.IsMissing);
                Assert.True(Shown<Border>(window, "ProfileMissing"));
                Assert.True(Shown<TextBox>(window, "ProfileNamesBox"));
                Assert.False(profile.SaveCommand.CanExecute(null));
                Assert.Equal(
                    ["The profile is empty: invoices cannot be told apart as income or expenses."],
                    profile.Warnings
                );

                // Checked on every edit: an IBAN that is not valid blocks saving.
                var musician = DatasetLabels.Load(Repo.Fixture).ProfilesByWorld[Repo.World];
                profile.Ibans = "DE00 1234 5678";
                Assert.True(profile.HasErrors);
                Assert.Equal(
                    "Not a valid IBAN (check digits, length or characters): DE00 1234 5678",
                    profile.IbansError
                );
                Assert.Equal("Correct the marked entries to save the profile.", profile.ErrorText);
                Assert.False(profile.SaveCommand.CanExecute(null));
                Assert.Contains(
                    "No name: an invoice is recognised as yours only by an IBAN, a VAT ID or a tax number.",
                    profile.Warnings
                );

                // Undo brings back the stored (empty) profile.
                profile.RevertCommand.Execute(null);
                Assert.Equal("", profile.Ibans);
                Assert.False(profile.HasErrors);
                Assert.False(profile.IsChanged);

                // The musician's details, one per line, a name twice.
                var name = musician.Names[0];
                profile.Names = string.Join("\n", [.. musician.Names, name.ToUpperInvariant()]);
                profile.Ibans = string.Join("\r\n", musician.Ibans);
                profile.VatIds = string.Join("\n", musician.VatIds);
                profile.TaxNumbers = string.Join("\n", musician.TaxNumbers);
                Assert.False(profile.HasErrors);
                Assert.Equal(
                    [$"Entered twice, saved once: {name.ToUpperInvariant()}"],
                    profile.Warnings
                );
                Assert.True(profile.SaveCommand.CanExecute(null));
                await profile.SaveCommand.ExecuteAsync(null);
                Assert.Equal("Profile saved. Unreviewed documents decided again: 1", main.Status);

                // Saved through the library: the profile file, the audit log, the document
                // decided again; every page refreshed.
                Assert.True(profile.Exists);
                Assert.False(profile.IsMissing);
                Assert.False(profile.IsChanged);
                Assert.False(Shown<Border>(window, "ProfileMissing"));
                Assert.Equal(string.Join("\n", musician.Names), profile.Names);
                var saved = Json.Read<UserProfile>(Path.Combine(dialogs.Folder, "profile.json"));
                Assert.Equal(musician.Names, saved.Names);
                Assert.Equal("income", main.Documents.Single(d => d.Id == id).Direction);
                Assert.Equal("decided again with the profile", main.Audit.Entries[0].Action);
                Assert.Equal("profile saved", main.Audit.Entries[1].Action);
                main.Review.Selected = main.Review.Queue.Single(q => q.Id == id);
                await main.Review.Loaded;
                Assert.DoesNotContain(
                    "No user profile: income or expense is guessed",
                    main.Review.Reasons
                );

                // The texts follow the language; the entries stay as typed.
                profile.TaxNumbers = "12/345";
                main.SelectedLanguage = UiLanguages.German;
                Assert.Equal(
                    ["Eine Steuernummer hat meist 10 bis 13 Ziffern: 12/345"],
                    profile.Warnings
                );
                main.SelectedLanguage = UiLanguages.English;
                profile.RevertCommand.Execute(null);

                // Opened again, the archive shows its saved profile.
                await main.OpenAsync(dialogs.Folder);
                Assert.True(profile.Exists);
                Assert.Equal(string.Join("\n", musician.Names), profile.Names);
                window.Close();
                return true;
            },
            CancellationToken.None
        );
        Assert.True(done);
    }

    private static bool Shown<TControl>(Avalonia.Visual root, string name)
        where TControl : Control =>
        root.GetVisualDescendants()
            .OfType<TControl>()
            .Any(c => c.Name == name && c.IsEffectivelyVisible);
}

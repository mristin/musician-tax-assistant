using Avalonia.Headless;
using Avalonia.VisualTree;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;

namespace MusicianTax.Desktop.Tests;

/// <summary>Editing line items on the review page, headless (S29, D43).</summary>
public sealed class LineItemFlowTests
{
    [Fact]
    public async Task Lines_are_edited_checked_undone_and_saved_as_a_correction()
    {
        using var tmp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        // The scenario returns a value: Dispatch then waits until it is done.
        var done = await session.Dispatch(
            async () =>
            {
                var dialogs = new FakeDialogs { Folder = Path.Combine(tmp.Path, "Archiv") };
                Repo.WriteProfile(dialogs.Folder);
                using var main = new MainWindowViewModel(Repo.Options, Repo.Models, dialogs);
                var window = new MainWindow { DataContext = main };
                window.Show();
                await main.OpenArchiveCommand.ExecuteAsync(null);
                // A till receipt with three lines: Autowäsche 2 × 17,95, Scheibenreiniger,
                // Super E10; gross 91,91.
                await main.ImportFilesAsync([Repo.Pdf("doc_fh73pwa00j8qsa82t01b")]);
                var review = main.Review;
                await review.Loaded;
                Ui.Settle();
                Assert.True(review.ShowLines);
                Assert.Equal(3, review.Lines.Count);
                Assert.Equal("Line 1", review.Lines[0].NumberText);
                Assert.Equal("35,90", review.Lines[0].LineTotal);
                Assert.Empty(review.LineWarnings);
                Assert.False(review.LinesChanged);
                // The section is on screen, with a card per line.
                var cards = window
                    .GetVisualDescendants()
                    .OfType<Avalonia.Controls.ComboBox>()
                    .Count(c => c.Name == "LinePurposeBox" && c.IsEffectivelyVisible);
                Assert.Equal(3, cards);

                // Doubts are shown at once: quantity × unit price and the sum of the lines.
                review.Lines[0].Quantity = "3";
                Assert.Equal(
                    ["Line 1: quantity × unit price = €53.85, but the line total is €35.90."],
                    review.LineWarnings
                );
                review.Lines[0].LineTotal = "53,85";
                Assert.Equal(
                    "The lines add up to €109.86; the net total is –, the gross total €91.91.",
                    Assert.Single(review.LineWarnings)
                );

                // A value that does not parse blocks confirming.
                review.Lines[1].LineTotal = "fünf";
                Assert.True(review.HasLineErrors);
                Assert.Equal("Line total: not a valid value: fünf", review.Lines[1].Error);
                Assert.False(review.ConfirmCommand.CanExecute(null));

                // Undo brings back every line as stored, also a deleted one.
                review.DeleteLineCommand.Execute(review.Lines[2]);
                Assert.Equal(2, review.Lines.Count);
                review.RevertCommand.Execute(null);
                Assert.Equal(3, review.Lines.Count);
                Assert.Equal("Line 3", review.Lines[2].NumberText);
                Assert.Equal("35,90", review.Lines[0].LineTotal);
                Assert.False(review.HasLineErrors);
                Assert.Empty(review.LineWarnings);
                Assert.False(review.LinesChanged);
                Assert.True(review.ConfirmCommand.CanExecute(null));

                // A new line needs a total; then edit, delete and give purposes.
                review.AddLineCommand.Execute(null);
                var added = review.Lines[^1];
                Assert.Equal("Line 4", added.NumberText);
                Assert.Equal("A line needs a line total.", added.Error);
                added.Description = "Kaffee";
                added.LineTotal = "2,50";
                added.VatRate = review.VatRateOptions.Single(o => o.Key == "7 %");
                added.Purpose = review.PurposeOptions.Single(o => o.Key == "private");
                Assert.False(review.HasLineErrors);
                review.Lines[0].Purpose = review.PurposeOptions.Single(o => o.Key == "travel");
                review.DeleteLineCommand.Execute(review.Lines[1]);
                Assert.True(review.LinesChanged);
                var id = review.Selected!.Id;
                await review.ConfirmCommand.ExecuteAsync(null);
                Assert.Equal(
                    $"Document {id}: corrections saved (3); its template learned them.",
                    main.Status
                );

                // Saved as a correction: reviewed, the lines and purposes stored, audited.
                var row = main.Documents.Single(d => d.Id == id);
                Assert.True(row.Reviewed);
                Assert.Equal(3, row.Fields.LineItems.Count);
                Assert.Equal(["travel", null, "private"], row.LinePurposes);
                Assert.Contains(
                    "\"lines\":[",
                    main.Audit.Entries[0].Detail,
                    StringComparison.Ordinal
                );

                // Shown again (reviewed documents included): the saved lines, nothing changed.
                review.ShowReviewed = true;
                review.Selected = review.Queue.Single(q => q.Id == id);
                await review.Loaded;
                Assert.Equal(3, review.Lines.Count);
                Assert.Equal("Kaffee", review.Lines[2].Description);
                Assert.Equal("private", review.Lines[2].Purpose.Key);
                Assert.False(review.LinesChanged);

                // The texts follow the language, the values stay as printed.
                main.SelectedLanguage = UiLanguages.German;
                Assert.Equal("Position 1", review.Lines[0].NumberText);
                Assert.Equal("Wie der Beleg", review.PurposeOptions[0].Label);
                main.SelectedLanguage = UiLanguages.English;
                window.Close();
                return true;
            },
            CancellationToken.None
        );
        Assert.True(done);
    }
}

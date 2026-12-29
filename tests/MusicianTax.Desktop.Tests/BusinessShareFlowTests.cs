using Avalonia.Headless;
using Avalonia.VisualTree;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;

namespace MusicianTax.Desktop.Tests;

/// <summary>The business share of an expense used privately too, on the review page, headless (S36, D48).</summary>
public sealed class BusinessShareFlowTests
{
    [Fact]
    public async Task A_business_share_is_checked_undone_saved_and_counted()
    {
        using var tmp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        await session.Run(async () =>
        {
            var dialogs = new FakeDialogs { Folder = Path.Combine(tmp.Path, "Archiv") };
            Repo.WriteProfile(dialogs.Folder);
            using var main = new MainWindowViewModel(Repo.Options, Repo.Models, dialogs);
            var window = new MainWindow { DataContext = main };
            window.Show();
            await main.OpenArchiveCommand.ExecuteAsync(null);
            // A till receipt (an expense), gross 91,91.
            await main.ImportFilesAsync([Repo.Pdf("doc_fh73pwa00j8qsa82t01b")]);
            var review = main.Review;
            await review.Loaded;
            Ui.Settle();
            Assert.True(review.ShowBusinessShare);
            Assert.Equal("", review.BusinessShare);
            Assert.False(review.BusinessShareChanged);
            Assert.True(
                window
                    .GetVisualDescendants()
                    .OfType<Avalonia.Controls.TextBox>()
                    .Single(t => t.Name == "BusinessShareBox")
                    .IsEffectivelyVisible
            );

            // A share that is no whole percentage blocks confirming.
            review.BusinessShare = "120";
            Assert.True(review.HasBusinessShareError);
            Assert.Equal("Enter a whole number from 0 to 100.", review.BusinessShareError);
            Assert.False(review.ConfirmCommand.CanExecute(null));
            review.BusinessShare = "60 %";
            Assert.False(review.HasBusinessShareError);
            Assert.True(review.ConfirmCommand.CanExecute(null));

            // Undo brings back the stored share (none).
            review.RevertCommand.Execute(null);
            Assert.Equal("", review.BusinessShare);

            review.BusinessShare = "60";
            Assert.True(review.BusinessShareChanged);
            var id = review.Selected!.Id;
            await review.ConfirmCommand.ExecuteAsync(null);
            Assert.Equal(
                $"Document {id}: corrections saved (1); its template learned them.",
                main.Status
            );
            var row = main.Documents.Single(d => d.Id == id);
            Assert.True(row.Reviewed);
            Assert.Equal(60, row.BusinessShare);
            Assert.Contains(
                "\"business_share\":{\"before\":null,\"after\":60}",
                main.Audit.Entries[0].Detail,
                StringComparison.Ordinal
            );

            // Shown again: the stored share, nothing changed.
            review.ShowReviewed = true;
            review.Selected = review.Queue.Single(q => q.Id == id);
            await review.Loaded;
            Assert.Equal("60", review.BusinessShare);
            Assert.False(review.BusinessShareChanged);

            // The draft counts 60 % of the receipt's net and VAT (each rounded to the cent:
            // 55.14 of 91.91) and says so.
            await main.TaxDraft.BuildAsync();
            var draft = main.TaxDraft.Draft!;
            var key = id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.Contains($"business_share:{key}:60", draft.Warnings);
            Assert.Equal(5514, draft.Contributions.Where(c => c.Document == key).Sum(c => c.Gross));
            Assert.Contains(
                $"#{key} counts only with its business share",
                string.Join("\n", main.TaxDraft.Warnings),
                StringComparison.Ordinal
            );
            window.Close();
        });
    }

    [Fact]
    public void Mixed_use_reasons_and_draft_notes_are_translated()
    {
        foreach (var code in UiLanguages.Codes())
        {
            using (Lang.Use(UiLanguages.Get(code)!))
            {
                var t = Localizer.Current.T;
                Assert.Equal(t.ReasonMixedUse, Reasons.Of("mixed_use"));
                Assert.Equal(
                    t.ExcludedPrivateShare,
                    Reasons.Exclusion("business share 0 % (private)")
                );
                var share = Reasons.Warning("business_share:7:60");
                var low = Reasons.Warning("business_share:7:5");
                Assert.Contains(Display.Percent(0.6), share, StringComparison.Ordinal);
                Assert.Contains(Display.Percent(0.05), low, StringComparison.Ordinal);
                Assert.Contains("§ 15 Abs. 1 Satz 2 UStG", low, StringComparison.Ordinal);
                Assert.NotEqual(share, low);
                foreach (var text in new[] { share, low })
                {
                    Assert.DoesNotContain("business_share", text, StringComparison.Ordinal);
                }
            }
        }
    }
}

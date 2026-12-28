using Avalonia.Headless;
using Avalonia.VisualTree;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.Tests;

/// <summary>The main workflow through the view models, in the real window, headless.</summary>
public sealed class WorkflowTests
{
    private static readonly string[] Files =
    [
        Repo.Pdf("doc_dv318kjvyaqbr357cez1"), // outgoing invoice
        Repo.Pdf("doc_g4wzn9ggsbr7y0zbwre5"), // incoming invoice
        Repo.Pdf("doc_fh73pwa00j8qsa82t01b"), // till receipt
        Repo.Pdf("doc_s7rxstcn690w939f3jaq"), // bank statement
    ];

    [Fact]
    public async Task Import_review_correct_reconcile_draft_export_and_back_up()
    {
        using var tmp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        await session.Dispatch(
            async () =>
            {
                var dialogs = new FakeDialogs { Folder = Path.Combine(tmp.Path, "Archiv") };
                Repo.WriteProfile(dialogs.Folder);
                using var main = new MainWindowViewModel(Repo.Options, Repo.Models, dialogs);
                var window = new MainWindow { DataContext = main };
                window.Show();
                Assert.False(main.ImportCommand.CanExecute(null));

                await main.OpenArchiveCommand.ExecuteAsync(null);
                Assert.True(main.IsArchiveOpen);
                Assert.Equal("Archiv", main.ArchiveName);
                Assert.True(main.ImportCommand.CanExecute(null));

                // Import: every file goes through the pipeline into the archive.
                dialogs.Documents = Files;
                await main.ImportCommand.ExecuteAsync(null);
                Assert.Equal(Files.Length, main.Documents.Count);
                Assert.StartsWith(
                    $"{Files.Length} added, 0 already",
                    main.Status,
                    StringComparison.Ordinal
                );
                await main.ImportFilesAsync([Files[0]]);
                Assert.StartsWith("0 added, 1 already", main.Status, StringComparison.Ordinal);

                // The queue holds every unreviewed document, riskiest first.
                var queue = main.Review.Queue;
                Assert.Equal(Files.Length, queue.Count);
                Assert.All(queue.Zip(queue.Skip(1)), p =>
                    Assert.True(p.First.Risk >= p.Second.Risk)
                );
                Assert.Same(queue[0], main.Review.Selected);

                // The document is drawn next to its fields; the selected field is marked on the page.
                var invoice = queue.Single(q =>
                    main.Documents.Single(d => d.Id == q.Id).OriginalName
                    == "doc_dv318kjvyaqbr357cez1.pdf"
                );
                main.Review.Selected = invoice;
                await main.Review.Loaded;
                Assert.NotEmpty(main.Review.Pages);
                Assert.Contains(main.Review.Fields, f => f.Key == "gross_total");
                var gross = main.Review.Fields.Single(f => f.Key == "gross_total");
                Assert.Equal(FieldStates.Present, gross.State);
                main.Review.SelectedField = gross;
                Assert.True(gross.IsSelected);
                Assert.Contains(main.Review.Pages[0].Highlights, h => h.Current);
                Ui.Settle();

                // A correction: saved, reviewed, audited; the queue moves on.
                var number = main.Review.Fields.Single(f => f.Key == "document_number");
                number.Text = "RE-TEST-1";
                Assert.True(number.IsChanged);
                await main.Review.ConfirmCommand.ExecuteAsync(null);
                var row = main.Documents.Single(d => d.Id == invoice.Id);
                Assert.True(row.Reviewed);
                var corrected = Assert.IsType<FieldValue<string>.Present>(
                    row.Fields.DocumentNumber
                );
                Assert.Equal("RE-TEST-1", corrected.Value);
                Assert.DoesNotContain(main.Review.Queue, q => q.Id == invoice.Id);
                Assert.Contains(main.Audit.Entries, e => e.Action == "corrected");
                Assert.Equal(Files.Length - 1, main.Review.OpenCount);

                // Reviewed documents can be shown again.
                main.Review.ShowReviewed = true;
                Assert.Contains(main.Review.Queue, q => q.Id == invoice.Id && q.Reviewed);

                // Reconciliation ran over the archive.
                Assert.NotNull(main.Payments.Result);
                Assert.Contains("bank statement", main.Payments.Summary, StringComparison.Ordinal);

                // The tax draft is marked as a draft and counts the reviewed invoice only.
                Assert.Contains(
                    "nicht zur Abgabe",
                    main.TaxDraft.Heading,
                    StringComparison.Ordinal
                );
                Assert.NotNull(main.TaxDraft.Draft);
                Assert.Contains(main.TaxDraft.Warnings, w =>
                    w.Contains("unreviewed", StringComparison.Ordinal)
                );
                var counted = main.TaxDraft.Draft!.Lines.SelectMany(l => l.Documents).ToList();
                Assert.All(counted, d =>
                    Assert.Equal(
                        invoice.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        d
                    )
                );
                main.TaxDraft.IncludeUnreviewed = true;
                await main.TaxDraft.BuildAsync();
                Assert.Contains(
                    "unreviewed documents included",
                    main.TaxDraft.CountsText,
                    StringComparison.Ordinal
                );

                // Export and backup.
                dialogs.SavePath = Path.Combine(tmp.Path, "documents.csv");
                await main.ExportCommand.ExecuteAsync(null);
                Assert.Equal(Files.Length + 1, File.ReadAllLines(dialogs.SavePath).Length);
                dialogs.SavePath = Path.Combine(tmp.Path, "backup.zip");
                await main.BackupCommand.ExecuteAsync(null);
                Assert.True(File.Exists(dialogs.SavePath));
                dialogs.SavePath = Path.Combine(tmp.Path, "draft.md");
                await main.TaxDraft.SaveCommand.ExecuteAsync(null);
                Assert.Contains(
                    "ENTWURF",
                    await File.ReadAllTextAsync(dialogs.SavePath),
                    StringComparison.Ordinal
                );

                // The window shows the pages.
                main.SelectedTab = 0;
                Ui.Settle();
                Assert.Contains(window.GetVisualDescendants().OfType<Controls.PageView>(), p =>
                    p.IsEffectivelyVisible && p.Bounds.Width > 100
                );
                window.Close();
            },
            CancellationToken.None
        );
    }
}

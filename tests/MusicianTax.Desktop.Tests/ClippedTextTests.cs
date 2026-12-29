using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.VisualTree;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;
using Xunit.Abstractions;

namespace MusicianTax.Desktop.Tests;

/// <summary>
/// No text is cut off, in any interface language, at the default and at the smallest window
/// size: every page, the first-start language chooser, the opened drop-downs, the line
/// items of a document with doubts and an error, the business share of an expense with its
/// error, the profile page with errors and warnings,
/// and the question before a restore. A text that
/// must stay in a fixed width is shortened with an ellipsis and shows in full in a tooltip.
/// Set <c>MTAX_CLIP_REPORT</c> to a file to list every finding (also the allowed ones), and
/// <c>MTAX_CLIP_SHOTS</c> to a folder to save the window and the drop-downs per language
/// (<c>MTAX_CLIP_SHOT_LANGUAGES</c>, for example <c>it,ar</c>, limits them to some languages).
/// </summary>
public sealed class ClippedTextTests(ITestOutputHelper output)
{
    /// <summary>Documents with long class, subtype, purpose and reason texts.</summary>
    private static readonly string[] Files =
    [
        Repo.Pdf("doc_dv318kjvyaqbr357cez1"), // outgoing invoice
        Repo.Pdf("doc_g4wzn9ggsbr7y0zbwre5"), // incoming invoice
        Repo.Pdf("doc_fh73pwa00j8qsa82t01b"), // till receipt
        Repo.Pdf("doc_qcpkkyxf2pkdzerc5a89"), // hotel folio
        Repo.Pdf("doc_efhx7njwbftt7ftvsxs3"), // royalty statement
        Repo.Pdf("doc_ztar3x7qqy122b7qf6vd"), // insurance premium notice
        Repo.Pdf("doc_2rsf6rya79nzww1wfe2b"), // contribution notice
        Repo.Pdf("doc_3117n6aqtepjv2056ayh"), // performance contract
        Repo.Pdf("doc_6d8xtcjje72vqf75gtxx"), // supplier credit note
        Repo.Pdf("doc_s7rxstcn690w939f3jaq"), // bank statement
        Repo.Pdf("doc_vagh8zr20m9nc4d5b4en"), // newsletter (out of scope)
    ];

    /// <summary>The window's default and smallest size (MainWindow.axaml).</summary>
    private static readonly (int Width, int Height)[] Sizes = [(1440, 900), (1000, 640)];

    [Fact]
    public async Task No_text_is_cut_off_in_any_language()
    {
        using var tmp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        var report = new StringBuilder();
        var failures = new List<string>();
        var shots = Environment.GetEnvironmentVariable("MTAX_CLIP_SHOTS");
        await session.Run(async () =>
        {
            // The first-start chooser and the welcome page, before an archive is open.
            var settings = new SettingsStore(
                Path.Combine(tmp.Path, "settings", SettingsStore.FileName)
            );
            using (
                var first = new MainWindowViewModel(
                    Repo.Options,
                    Repo.Models,
                    new FakeDialogs(),
                    settings
                )
            )
            {
                var window = new MainWindow { DataContext = first };
                window.Show();
                await Scan(window, first, "chooser", report, failures, shots);
                first.ConfirmLanguageCommand.Execute(null);
                await Scan(window, first, "welcome", report, failures, shots);
                window.Close();
            }

            Localizer.Current.Language = UiLanguages.English;
            var dialogs = new FakeDialogs { Folder = Path.Combine(tmp.Path, "Archiv") };
            Repo.WriteProfile(dialogs.Folder);
            using var main = new MainWindowViewModel(Repo.Options, Repo.Models, dialogs);
            var archive = new MainWindow { DataContext = main };
            archive.Show();
            await main.OpenArchiveCommand.ExecuteAsync(null);
            Collect(archive, "opened", report, failures);
            dialogs.Documents = Files;
            await main.ImportCommand.ExecuteAsync(null);
            Collect(archive, "imported", report, failures);
            await main.TaxDraft.BuildAsync();
            report.AppendLine($"# {main.Status}; queue {main.Review.Queue.Count}");
            await Scan(archive, main, "archive", report, failures, shots);
            archive.Close();
            ScanConfirmation(report, failures, shots);
            Localizer.Current.Language = UiLanguages.English;
        });

        if (Environment.GetEnvironmentVariable("MTAX_CLIP_REPORT") is { Length: > 0 } file)
        {
            await File.WriteAllTextAsync(file, report.ToString());
        }

        foreach (var failure in failures.Take(200))
        {
            output.WriteLine(failure);
        }

        Assert.True(
            failures.Count == 0,
            $"{failures.Count} texts cut off:\n" + string.Join("\n", failures.Take(40))
        );
    }

    /// <summary>The question before a restore replaces an archive, in every language, with a long path.</summary>
    private static void ScanConfirmation(
        StringBuilder report,
        List<string> failures,
        string? folder
    )
    {
        var only = Environment.GetEnvironmentVariable("MTAX_CLIP_SHOT_LANGUAGES")?.Split(',');
        foreach (var language in UiLanguages.All)
        {
            Localizer.Current.Language = language;
            var t = Localizer.Current.T;
            var dialog = new ConfirmDialog
            {
                DataContext = new Confirmation(
                    t.RestoreConfirmTitle,
                    Localizer.Format(
                        t.RestoreConfirmText,
                        "/home/musician/Documents/Steuer/Archiv-2026-Belege-Musikschule-und-Konzerte",
                        Localizer.Plural(t.DocumentCount, 1234),
                        "archive-backup-2026-12-29.zip",
                        Localizer.Plural(t.DocumentCount, 1201)
                    ),
                    t.RestoreReplace,
                    t.Cancel
                ),
            };
            dialog.Show();
            Ui.Settle();
            Collect(dialog, $"{language.Code} confirm", report, failures);
            if (folder is not null && (only is null || only.Contains(language.Code)))
            {
                Save(dialog, Path.Combine(folder, $"confirm-{language.Code}.png"));
            }

            dialog.Close();
        }
    }

    /// <summary>Every language and size; on the archive, every page, document and drop-down.</summary>
    private static async Task Scan(
        MainWindow window,
        MainWindowViewModel main,
        string stage,
        StringBuilder report,
        List<string> failures,
        string? folder
    )
    {
        var only = Environment.GetEnvironmentVariable("MTAX_CLIP_SHOT_LANGUAGES")?.Split(',');
        foreach (var language in UiLanguages.All)
        {
            var shots = only is null || only.Contains(language.Code) ? folder : null;
            main.SelectedLanguage = language;
            foreach (var (width, height) in Sizes)
            {
                window.Width = width;
                window.Height = height;
                Ui.Settle();
                var where = $"{language.Code} {width}x{height} {stage}";
                if (stage != "archive")
                {
                    Collect(window, where, report, failures);
                    Shoot(window, shots, $"{stage}-{language.Code}-{width}");
                    continue;
                }

                for (var tab = 0; tab < 5; tab++)
                {
                    main.SelectedTab = tab;
                    Ui.Settle();
                    Collect(window, $"{where} tab{tab}", report, failures);
                    Shoot(window, shots, $"tab{tab}-{language.Code}-{width}");
                }

                // The profile page with the note for a missing profile, an error in every
                // list and warnings (S30), at the top and scrolled to the buttons; then undone.
                var stored = main.Session!.Service.Profile;
                main.Profile.Load(null);
                main.Profile.Names = "1234";
                main.Profile.Ibans = "DE00 1234 5678";
                main.Profile.VatIds = "DE123";
                main.Profile.TaxNumbers = "21/815/0815O\n12/345\n12/345";
                main.SelectedTab = 4;
                Ui.Settle();
                Collect(window, $"{where} profile", report, failures);
                Shoot(window, shots, $"profile-{language.Code}-{width}");
                window
                    .GetVisualDescendants()
                    .OfType<Button>()
                    .Single(b => b.Name == "ProfileSaveButton")
                    .BringIntoView();
                Ui.Settle();
                Collect(window, $"{where} profile end", report, failures);
                Shoot(window, shots, $"profile-end-{language.Code}-{width}");
                main.Profile.Load(stored);

                main.SelectedTab = 0;
                // Every document: its title, summary (class and subtype), reasons and fields.
                foreach (var item in main.Review.Queue.ToList())
                {
                    main.Review.Selected = item;
                    await main.Review.Loaded;
                    Ui.Settle();
                    Collect(window, $"{where} review {item.ClassText}", report, failures);
                    // The class drop-down with the document's class selected and opened.
                    Open(
                        window,
                        "ClassBox",
                        $"{where} review {item.ClassText}",
                        report,
                        failures,
                        null
                    );
                }

                // The line items of the till receipt with doubts, an error, and the
                // drop-downs of a line (S29); then undone.
                var receipt = main.Review.Queue.Single(q =>
                    main.Documents.Single(d => d.Id == q.Id).OriginalName
                    == "doc_fh73pwa00j8qsa82t01b.pdf"
                );
                main.Review.Selected = receipt;
                await main.Review.Loaded;
                // The business share of the receipt with its error and hint (S36), scrolled
                // into view.
                main.Review.BusinessShare = "120";
                Ui.Settle();
                window
                    .GetVisualDescendants()
                    .OfType<Border>()
                    .Single(b => b.Name == "BusinessShareSection")
                    .BringIntoView();
                Ui.Settle();
                Collect(window, $"{where} review business share", report, failures);
                Shoot(window, shots, $"share-{language.Code}-{width}");
                main.Review.RevertCommand.Execute(null);
                main.Review.Lines[0].Quantity = "3";
                main.Review.Lines[1].LineTotal = "1,00";
                main.Review.AddLineCommand.Execute(null);
                main.Review.Lines[^1].Quantity = "x";
                Ui.Settle();
                // Scrolled to the end of the section: the doubts, the error and Add line.
                window
                    .GetVisualDescendants()
                    .OfType<Button>()
                    .Single(b => b.Name == "AddLineButton")
                    .BringIntoView();
                Ui.Settle();
                Collect(window, $"{where} review lines", report, failures);
                Shoot(window, shots, $"lines-{language.Code}-{width}");
                Open(window, "LineVatBox", $"{where} review lines", report, failures, null);
                Open(window, "LinePurposeBox", $"{where} review lines", report, failures, null);
                main.Review.RevertCommand.Execute(null);
                Ui.Settle();

                Open(
                    window,
                    "ClassBox",
                    where,
                    report,
                    failures,
                    shots is null ? null : Path.Combine(shots, $"classbox-{language.Code}-{width}")
                );
                Open(
                    window,
                    "LanguageBox",
                    where,
                    report,
                    failures,
                    shots is null
                        ? null
                        : Path.Combine(shots, $"languagebox-{language.Code}-{width}")
                );
            }
        }
    }

    private static void Open(
        MainWindow window,
        string name,
        string where,
        StringBuilder report,
        List<string> failures,
        string? shot
    )
    {
        // The first visible one (a line item has its own drop-downs).
        var box = window
            .GetVisualDescendants()
            .OfType<ComboBox>()
            .FirstOrDefault(c => c.Name == name && c.IsEffectivelyVisible);
        if (box is null)
        {
            return;
        }

        box.IsDropDownOpen = true;
        Ui.Settle();
        var popup = box.GetVisualDescendants().OfType<Popup>().Single();
        if (popup.Child is { } child && TopLevel.GetTopLevel(child) is Visual root)
        {
            Collect(root, $"{where} {name} open", report, failures);
            if (shot is not null)
            {
                if (root is TopLevel top)
                {
                    Save(top, shot + "-popup.png");
                }

                Save(window, shot + ".png");
            }
        }

        box.IsDropDownOpen = false;
        Ui.Settle();
    }

    private static void Collect(
        Visual root,
        string where,
        StringBuilder report,
        List<string> failures
    )
    {
        if (Environment.GetEnvironmentVariable("MTAX_CLIP_PROGRESS") is { Length: > 0 } progress)
        {
            File.AppendAllText(progress, where + "\n");
        }

        // The window's own box without the drop-downs (they are scanned separately).
        foreach (var f in TextClipping.Find(root))
        {
            var line =
                $"{where} | {f.Kind} | {f.Element} | {f.Text.ReplaceLineEndings(" ")} | {f.Detail}";
            report.AppendLine(line);
            if (f.Kind != ClipKind.TrimmedWithTip)
            {
                failures.Add(line);
            }
        }
    }

    private static void Shoot(MainWindow window, string? folder, string name)
    {
        if (folder is not null)
        {
            Save(window, Path.Combine(folder, name + ".png"));
        }
    }

    private static void Save(TopLevel top, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Ui.Settle();
        using var frame = top.CaptureRenderedFrame();
        frame?.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
    }
}

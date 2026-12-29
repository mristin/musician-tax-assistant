using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using MusicianTax.Archive;
using MusicianTax.Desktop;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Screenshots;

/// <summary>Dialogs answered by the script.</summary>
internal sealed class ScriptedDialogs : IDialogService
{
    public string? Folder { get; set; }

    public IReadOnlyList<string> Documents { get; set; } = [];

    public Task<string?> PickArchiveFolderAsync() => Task.FromResult(Folder);

    public Task<IReadOnlyList<string>> PickDocumentsAsync() => Task.FromResult(Documents);

    public Task<string?> PickSaveFileAsync(
        string title,
        string suggestedName,
        IReadOnlyList<string> extensions
    ) => Task.FromResult<string?>(null);

    public Task<string?> PickOpenFileAsync(
        string title,
        string filterName,
        IReadOnlyList<string> extensions
    ) => Task.FromResult<string?>(null);

    public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);

    public Task<bool> ConfirmAsync(Confirmation confirmation) => Task.FromResult(false);
}

/// <summary>
/// Renders the real window with Avalonia.Headless and Skia on the synthetic fixture
/// (tests/fixtures/synthetic) and writes the README screenshots. Run from the repository root:
/// <c>dotnet run --project dev/screenshots -- [--out docs/images] [--no-ocr] [--language en]
/// [--shots review,tax-draft]</c>. In another language than English the files are named
/// <c>&lt;shot&gt;-&lt;code&gt;.png</c>; <c>--shots</c> writes only the named ones.
/// </summary>
internal static class Program
{
    private const int Width = 1600;
    private const int Height = 1000;

    /// <summary>The fixture's main world (one fictional musician-year) and one out-of-scope flyer.</summary>
    private const string World = "wld_dt4wnmjy6dch6x2jbh85";

    private static readonly string[] Documents =
    [
        "doc_dv318kjvyaqbr357cez1", // outgoing invoice
        "doc_g4wzn9ggsbr7y0zbwre5", // incoming invoice
        "doc_c65h7np9s8x571srsjfr", // incoming invoice, other layout
        "doc_fh73pwa00j8qsa82t01b", // till receipt
        "doc_sneh0vxgdj54vztvqmgd", // till receipt
        "doc_qcpkkyxf2pkdzerc5a89", // hotel folio
        "doc_efhx7njwbftt7ftvsxs3", // royalty statement
        "doc_ztar3x7qqy122b7qf6vd", // insurance premium notice
        "doc_2rsf6rya79nzww1wfe2b", // contribution notice
        "doc_3117n6aqtepjv2056ayh", // performance contract
        "doc_bb2nrx2ddkj39b7ax7d4", // cancellation
        "doc_6d8xtcjje72vqf75gtxx", // supplier credit note
        "doc_s7rxstcn690w939f3jaq", // bank statement
        "doc_pmxgn6rrx8a9p9d2v080", // scanned outgoing invoice (OCR)
        "doc_vagh8zr20m9nc4d5b4en", // newsletter (out of scope)
    ];

    /// <summary>The e-invoice of the world (XML only).</summary>
    private const string EInvoice = "doc_gt4g6yrgp2apyqzqwgvz";

    public static int Main(string[] args)
    {
        var outDir = "docs/images";
        var noOcr = false;
        var language = "en";
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--out" && i + 1 < args.Length)
            {
                outDir = args[++i];
            }
            else if (args[i] == "--no-ocr")
            {
                noOcr = true;
            }
            else if (args[i] == "--language" && i + 1 < args.Length)
            {
                language = args[++i];
            }
            else if (args[i] == "--shots" && i + 1 < args.Length)
            {
                _shots = [.. args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries)];
            }
        }

        _language = UiLanguages.Get(language)
            ?? throw new ArgumentException(
                $"Unknown language {language}; available: {string.Join(", ", UiLanguages.All.Select(l => l.Code))}"
            );
        _suffix = language == "en" ? "" : "-" + language;

        Directory.CreateDirectory(outDir);

        // The archive's folder name shows in the window; its parent does not.
        var parent = Path.Combine(Path.GetTempPath(), "mtax-screenshots");
        if (Directory.Exists(parent))
        {
            Directory.Delete(parent, recursive: true);
        }

        try
        {
            AppBuilder
                .Configure<App>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                .WithInterFont()
                .SetupWithoutStarting();

            // Run the scenario on the UI thread and keep the dispatcher loop alive meanwhile;
            // blocking on the task would deadlock the awaits inside the view models.
            using var done = new CancellationTokenSource();
            Exception? error = null;
            Dispatcher.UIThread.Post(async () =>
            {
                try
                {
                    await Run(outDir, Path.Combine(parent, "Archiv-2026"), noOcr);
                }
                catch (Exception e)
                {
                    error = e;
                }
                finally
                {
                    done.Cancel();
                }
            });
            Dispatcher.UIThread.MainLoop(done.Token);
            if (error is not null)
            {
                Console.Error.WriteLine(error);
                return 1;
            }

            return 0;
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(parent))
            {
                Directory.Delete(parent, recursive: true);
            }
        }
    }

    private static void Pump()
    {
        for (var i = 0; i < 5; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }

    /// <summary>The interface language of the screenshots.</summary>
    private static UiLanguage _language = null!;

    /// <summary>Appended to every file name (<c>-de</c>); empty for English.</summary>
    private static string _suffix = "";

    /// <summary>The shots to write; null for all.</summary>
    private static HashSet<string>? _shots;

    private static void Capture(MainWindow window, string outDir, string shot)
    {
        if (_shots is not null && !_shots.Contains(shot))
        {
            return;
        }

        var path = Path.Combine(outDir, shot + _suffix + ".png");
        Pump();
        using var frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("No frame rendered");
        frame.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        Console.WriteLine($"Wrote {path}");
    }

    private static async Task Run(string outDir, string archive, bool noOcr)
    {
        var fixture = Path.Combine("tests", "fixtures", "synthetic");
        // Relative paths keep the window free of local folder names.
        var options = DesktopOptions.Parse(
            noOcr ? ["--models", "models", "--no-ocr"] : ["--models", "models"]
        );
        using var models = new ModelSource(options.Models);
        var dialogs = new ScriptedDialogs { Folder = archive };
        // A fresh settings file next to the archive (never the user's own): the first-start
        // language chooser shows, the script picks the language and confirms it.
        var settings = new SettingsStore(
            Path.Combine(Path.GetDirectoryName(archive)!, "settings", SettingsStore.FileName)
        );
        using var main = new MainWindowViewModel(options, models, dialogs, settings);
        var window = new MainWindow
        {
            DataContext = main,
            Width = Width,
            Height = Height,
        };
        window.Show();
        main.SelectedLanguage = _language;
        Capture(window, outDir, "language");
        main.ConfirmLanguageCommand.Execute(null);
        Capture(window, outDir, "welcome");

        // The fictional musician of the world, so that income and expenses are told apart.
        Directory.CreateDirectory(archive);
        var labels = DatasetLabels.Load(fixture);
        // Normalized as the profile page saves it (IBANs in groups of four).
        var profile = ProfileEditing.Check(labels.ProfilesByWorld[World]).Profile;
        File.WriteAllBytes(Path.Combine(archive, "profile.json"), Json.ToBytes(profile));
        await main.OpenArchiveCommand.ExecuteAsync(null);

        dialogs.Documents =
        [
            .. Documents.Select(id => Path.Combine(fixture, "pdf", id + ".pdf")),
            Path.Combine(fixture, "xml", EInvoice + ".xml"),
        ];
        await main.ImportCommand.ExecuteAsync(null);
        Console.WriteLine(main.Status);

        // Review: an invoice with its gross total selected and marked on the page.
        var review = main.Review;
        var invoice = review.Queue.First(q =>
            main.Documents.Single(d => d.Id == q.Id).OriginalName == Documents[0] + ".pdf"
        );
        review.Selected = invoice;
        await review.Loaded;
        review.SelectedField = review.Fields.FirstOrDefault(f => f.Key == "gross_total");
        Capture(window, outDir, "review");

        // The riskiest document: reasons and fields that need attention.
        review.Selected = review.Queue[0];
        await review.Loaded;
        Capture(window, outDir, "review-risky");

        // The user sets the class of documents in layouts the classifier has not seen and
        // flagged as out of scope (as the fixture labels say; the newsletter stays out).
        foreach (var row in main.Documents.Where(d => d.Class == "unknown").ToList())
        {
            var id = Path.GetFileNameWithoutExtension(row.OriginalName);
            if (labels.Labels.TryGetValue(id, out var truth) && truth.Class != "unknown")
            {
                await review.ChangeClassAsync(row.Id, truth.Class);
            }
        }

        // Confirm everything but the three riskiest documents, as after a review session.
        foreach (var id in review.Queue.Skip(3).Select(q => q.Id).ToList())
        {
            // The queue is rebuilt after every confirmation: select by ID.
            review.Selected = review.Queue.Single(q => q.Id == id);
            await review.Loaded;
            await review.ConfirmCommand.ExecuteAsync(null);
        }

        main.SelectedTab = 1;
        Capture(window, outDir, "payments");
        main.SelectedTab = 2;
        Capture(window, outDir, "tax-draft");
        main.SelectedTab = 3;
        Capture(window, outDir, "audit-log");
        // The profile of the fictional musician, as saved (S30).
        main.SelectedTab = 4;
        Capture(window, outDir, "profile");
        window.Close();
    }
}

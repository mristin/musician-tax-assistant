using Avalonia;
using Avalonia.Headless;
using Avalonia.Threading;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Features;
using MusicianTax.Schema;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace MusicianTax.Desktop.Tests;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont();
}

/// <summary>Dialogs that answer with what the test set.</summary>
internal sealed class FakeDialogs : IDialogService
{
    public string? Folder { get; set; }

    public IReadOnlyList<string> Documents { get; set; } = [];

    public string? SavePath { get; set; }

    public Task<string?> PickArchiveFolderAsync() => Task.FromResult(Folder);

    public Task<IReadOnlyList<string>> PickDocumentsAsync() => Task.FromResult(Documents);

    public Task<string?> PickSaveFileAsync(
        string title,
        string suggestedName,
        IReadOnlyList<string> extensions
    ) => Task.FromResult(SavePath);

    /// <summary>The file to open (a backup to restore).</summary>
    public string? OpenPath { get; set; }

    /// <summary>The folder chosen as a target (a restore).</summary>
    public string? TargetFolder { get; set; }

    /// <summary>The answer to every confirmation.</summary>
    public bool ConfirmAnswer { get; set; }

    /// <summary>Every confirmation asked, in order.</summary>
    public List<Confirmation> Confirmations { get; } = [];

    public Task<string?> PickOpenFileAsync(
        string title,
        string filterName,
        IReadOnlyList<string> extensions
    ) => Task.FromResult(OpenPath);

    public Task<string?> PickFolderAsync(string title) => Task.FromResult(TargetFolder);

    public Task<bool> ConfirmAsync(Confirmation confirmation)
    {
        Confirmations.Add(confirmation);
        return Task.FromResult(ConfirmAnswer);
    }
}

/// <summary>Paths of the repository, the fixture and one shared set of models (no OCR: native PDFs only).</summary>
internal static class Repo
{
    public static string Root { get; } = FindRoot();

    public static string Fixture => Path.Combine(Root, "tests", "fixtures", "synthetic");

    /// <summary>The fictional musician of the fixture's main world.</summary>
    public const string World = "wld_dt4wnmjy6dch6x2jbh85";

    public static DesktopOptions Options { get; } =
        DesktopOptions.Parse(["--models", Path.Combine(Root, "models"), "--no-ocr"]);

    /// <summary>Loaded once for all tests (loading takes seconds).</summary>
    public static ModelSource Models { get; } = new(Options.Models);

    /// <summary>Native PDFs of the main world, by fixture ID.</summary>
    public static string Pdf(string id) => Path.Combine(Fixture, "pdf", id + ".pdf");

    /// <summary>Writes the fixture musician's profile into a new archive folder.</summary>
    public static void WriteProfile(string archive)
    {
        Directory.CreateDirectory(archive);
        var profile = DatasetLabels.Load(Fixture).ProfilesByWorld[World];
        File.WriteAllBytes(Path.Combine(archive, "profile.json"), Json.ToBytes(profile));
    }

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MusicianTax.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}

/// <summary>Runs the dispatcher until a task is done (the headless session has no message loop of its own).</summary>
internal static class Ui
{
    public static void Settle()
    {
        for (var i = 0; i < 3; i++)
        {
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }
    }
}

/// <summary>Runs a test scenario on the session's UI thread and waits until it is done.</summary>
/// <remarks>
/// <see cref="HeadlessUnitTestSession"/> has no <c>Dispatch(Func&lt;Task&gt;)</c>: an async lambda
/// without a return value binds to <c>Dispatch&lt;Task&gt;(Func&lt;Task&gt;)</c>, and awaiting that
/// waits only until the first <c>await</c> inside the scenario, so the rest may never run.
/// Use <see cref="Run"/> instead of <c>session.Dispatch</c>; a test checks the sources for it.
/// </remarks>
internal static class Scenario
{
    public static async Task Run(this HeadlessUnitTestSession session, Func<Task> scenario)
    {
        // Returning a value selects Dispatch<T>(Func<Task<T>>), which runs the dispatcher until
        // the whole scenario is done and rethrows its exceptions.
        var done = await session.Dispatch(
            async () =>
            {
                await scenario();
                return true;
            },
            CancellationToken.None
        );
        Assert.True(done);
    }
}

/// <summary>Sets the interface language for a test and restores English (the default) afterwards.</summary>
internal sealed class Lang : IDisposable
{
    private Lang(UiLanguage language) => Localizer.Current.Language = language;

    public static Lang Use(UiLanguage language) => new(language);

    public void Dispose() => Localizer.Current.Language = UiLanguages.English;
}

/// <summary>A temporary folder, deleted afterwards.</summary>
internal sealed class TempDir : IDisposable
{
    public string Path { get; } =
        System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            "mtax-desktop-tests-" + Guid.NewGuid().ToString("N")
        );

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}

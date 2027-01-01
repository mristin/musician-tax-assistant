using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicianTax.Archive;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>
/// The main window: open or create an archive, import documents, review, payments, tax
/// draft, audit log, the user profile, export, backup and restore. Everything runs on this computer; nothing is sent
/// anywhere. Every text follows the interface language (<see cref="Localizer"/>), which the
/// user chooses at the first start and can change in the toolbar at any time.
/// </summary>
public sealed partial class MainWindowViewModel : ViewModelBase, IWorkspace, IDisposable
{
    private readonly ModelSource _models;
    private readonly ModelPaths? _modelPaths;
    private readonly SettingsStore? _settings;

    /// <summary>The status line, built in the current language when shown.</summary>
    private Func<string> _status = () => T.Ready;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsArchiveOpen))]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyPropertyChangedFor(nameof(ArchiveName))]
    [NotifyPropertyChangedFor(nameof(ArchiveTip))]
    [NotifyPropertyChangedFor(nameof(CountsText))]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    [NotifyCanExecuteChangedFor(nameof(BackupCommand))]
    private ArchiveSession? _session;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand))]
    private bool _isBusy;

    [ObservableProperty]
    private string _busyText = "";

    [ObservableProperty]
    private int _selectedTab;

    /// <summary>The first-start language chooser covers the window until a language is confirmed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsUsable))]
    private bool _isChoosingLanguage;

    /// <summary>
    /// The window for an archive chosen in <paramref name="options"/>. With
    /// <paramref name="settings"/>, a saved language is applied and, if there is none, the
    /// language chooser is shown first (preselected from the operating system); without, the
    /// current language is kept and nothing is saved (tests and screenshots).
    /// </summary>
    public MainWindowViewModel(
        DesktopOptions options,
        ModelSource models,
        IDialogService dialogs,
        SettingsStore? settings = null
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        _models = models;
        _modelPaths = options.Models;
        _settings = settings;
        Dialogs = dialogs;
        if (settings is not null)
        {
            if (settings.LoadLanguage() is { } saved)
            {
                Localizer.Current.Language = saved;
            }
            else
            {
                Localizer.Current.Language = SystemLanguage.Detect();
                IsChoosingLanguage = true;
            }
        }

        Localizer.Current.PropertyChanged += OnLanguageChanged;
        TaxMapping? mapping = options.MappingFile is { } file ? Json.Read<TaxMapping>(file) : null;
        Review = new ReviewViewModel(this);
        Payments = new PaymentsViewModel(this);
        TaxDraft = new TaxDraftViewModel(this, mapping);
        Audit = new AuditViewModel();
        Profile = new ProfileViewModel(this);
    }

    /// <summary>The interface languages for the toolbar and the chooser.</summary>
    public IReadOnlyList<UiLanguage> Languages { get; } = UiLanguages.All;

    /// <summary>
    /// The interface language. Choosing one switches every text at once; outside the
    /// first-start chooser it is also saved.
    /// </summary>
    public UiLanguage SelectedLanguage
    {
        get => Localizer.Current.Language;
        set
        {
            if (value is null || value == Localizer.Current.Language)
            {
                return;
            }

            Localizer.Current.Language = value;
            if (!IsChoosingLanguage)
            {
                SaveLanguage();
            }
        }
    }

    /// <summary>
    /// The window's direction: right to left in Arabic (the layout is mirrored), else left to
    /// right; it follows every change of language, the first-start chooser included.
    /// </summary>
#pragma warning disable CA1822 // An instance property: the window binds to it and is notified.
    public Avalonia.Media.FlowDirection FlowDirection =>
        Localizer.Current.Language.Format.IsRightToLeft
            ? Avalonia.Media.FlowDirection.RightToLeft
            : Avalonia.Media.FlowDirection.LeftToRight;
#pragma warning restore CA1822

    /// <summary>False while the language chooser is shown.</summary>
    public bool IsUsable => !IsChoosingLanguage;

    /// <summary>Closes the first-start chooser and saves the language shown.</summary>
    [RelayCommand]
    private void ConfirmLanguage()
    {
        IsChoosingLanguage = false;
        SaveLanguage();
    }

    private void SaveLanguage()
    {
        if (_settings is null)
        {
            return;
        }

        try
        {
            _settings.SaveLanguage(Localizer.Current.Language);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            var reason = Describe(e);
            Report(() => F(T.SettingsNotSaved, reason));
        }
    }

    /// <summary>The UI thread; headless test sessions each have one of their own.</summary>
    private readonly int _thread = Environment.CurrentManagedThreadId;

    private void OnLanguageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Localizer.T) || Environment.CurrentManagedThreadId != _thread)
        {
            return;
        }

        OnPropertyChanged(nameof(SelectedLanguage));
        OnPropertyChanged(nameof(FlowDirection));
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(ModelsText));
        OnPropertyChanged(nameof(ArchiveName));
        OnPropertyChanged(nameof(ArchiveTip));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(CountsText));
        Review.Relocalize();
        Payments.Relocalize();
        TaxDraft.Relocalize();
        Audit.Relocalize();
        Profile.Relocalize();
    }

    /// <summary>The status line.</summary>
    public string Status => _status();

    public IDialogService Dialogs { get; }

    public ReviewViewModel Review { get; }

    public PaymentsViewModel Payments { get; }

    public TaxDraftViewModel TaxDraft { get; }

    public AuditViewModel Audit { get; }

    public ProfileViewModel Profile { get; }

    /// <summary>A newly opened archive shows its own profile; none without an archive.</summary>
    partial void OnSessionChanged(ArchiveSession? value) => Profile.Load(value?.Service.Profile);

    public string ModelsText =>
        _modelPaths is { } m
            ? F(m.NoOcr ? T.ModelsOcrOff : T.ModelsFound, m.ModelsDir)
            : T.ModelsMissing;

    /// <summary>Documents and how many are still to review; empty without an archive.</summary>
    public string CountsText =>
        Session is null
            ? ""
            : F(T.Counts, P(T.DocumentCount, Documents.Count), Documents.Count(d => !d.Reviewed));

    public IReadOnlyList<DocumentRow> Documents { get; private set; } = [];

    public bool IsArchiveOpen => Session is not null;

    public bool IsIdle => !IsBusy;

    /// <summary>The archive's folder name (the full path is in the tooltip).</summary>
    public string ArchiveName => Session is { } s ? Path.GetFileName(s.Root) : T.NoArchiveOpen;

    /// <summary>The archive's full path, or the name text when none is open (it may be shortened).</summary>
    public string ArchiveTip => Session is { } s ? s.Root : ArchiveName;

    /// <summary>The product name, the same in every language.</summary>
    public const string ProductName = "Musician Tax Assistant";

    public string Title => Session is not null ? $"{ArchiveName} – {ProductName}" : ProductName;

    /// <summary>A message for the status line. Only the messages of our own exceptions are shown; others by type.</summary>
    public static string Describe(Exception e) =>
        e switch
        {
            AggregateException { InnerException: { } inner } => Describe(inner),
            IngestionException or ArgumentException or InvalidOperationException or IOException =>
                e.Message,
            UnauthorizedAccessException => T.ErrorAccessDenied,
            _ => F(T.ErrorUnexpected, e.GetType().Name),
        };

    /// <summary>Shows a message in the status line; it is built again when the language changes.</summary>
    public void Report(Func<string> message)
    {
        _status = message;
        OnPropertyChanged(nameof(Status));
    }

    public async Task<bool> RunAsync(string busyText, Func<ArchiveSession, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (Session is not { } session)
        {
            return false;
        }

        IsBusy = true;
        BusyText = busyText;
        try
        {
            await work(session);
            return true;
        }
        catch (Exception e)
        {
            Report(() => Describe(e));
            return false;
        }
        finally
        {
            IsBusy = false;
            BusyText = "";
        }
    }

    /// <summary>Opens (or creates) the archive in <paramref name="root"/>; loads the models first if needed.</summary>
    public async Task OpenAsync(string root)
    {
        IsBusy = true;
        BusyText = T.BusyLoadingModels;
        try
        {
            var models = await _models.GetAsync();
            var session = await Task.Run(() => ArchiveSession.Open(root, models));
            Session?.Dispose();
            Session = session;
            Report(() => F(T.ArchiveOpened, ArchiveName));
        }
        catch (Exception e)
        {
            Report(() => Describe(e));
            return;
        }
        finally
        {
            IsBusy = false;
            BusyText = "";
        }

        await ReloadAsync();
    }

    public async Task ReloadAsync(long? select = null)
    {
        if (Session is not { } session)
        {
            return;
        }

        var (docs, audit) = await session.Run(s => (s.Store.Documents(), s.Store.AuditLog()));
        Documents = docs;
        Review.SetDocuments(docs, select);
        Audit.SetEntries(audit);
        OnPropertyChanged(nameof(CountsText));
        await Payments.RefreshAsync();
        await TaxDraft.BuildAsync();
    }

    [RelayCommand]
    private async Task OpenArchiveAsync()
    {
        if (await Dialogs.PickArchiveFolderAsync() is { } folder)
        {
            await OpenAsync(folder);
        }
    }

    private bool CanUseArchive() => Session is not null;

    [RelayCommand(CanExecute = nameof(CanUseArchive))]
    private async Task ImportAsync()
    {
        var files = await Dialogs.PickDocumentsAsync();
        if (files.Count > 0)
        {
            await ImportFilesAsync(files);
        }
    }

    /// <summary>Adds the files one by one: read, classify, extract, check, store.</summary>
    public async Task ImportFilesAsync(IReadOnlyList<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        int added = 0,
            duplicates = 0,
            failed = 0;
        Func<string>? lastError = null;
        long? first = null;
        for (var i = 0; i < files.Count; i++)
        {
            var path = files[i];
            var name = Path.GetFileName(path);
            AddResult? result = null;
            var ok = await RunAsync(F(T.BusyImporting, i + 1, files.Count, name), async s =>
                result = await s.Run(x => x.Service.Add(File.ReadAllBytes(path), name))
            );
            if (!ok || result is null)
            {
                failed++;
                lastError = _status;
                continue;
            }

            if (result.Duplicate)
            {
                duplicates++;
            }
            else
            {
                added++;
                first ??= result.Document.Id;
            }
        }

        Report(() =>
        {
            var summary = F(T.Imported, added, duplicates, failed);
            return lastError is null ? summary : F(T.ImportedLastError, summary, lastError());
        });
        await ReloadAsync(null);
        SelectedTab = 0;
    }

    [RelayCommand(CanExecute = nameof(CanUseArchive))]
    private async Task ExportAsync()
    {
        var path = await Dialogs.PickSaveFileAsync(
            T.DialogExport,
            T.ExportFileName,
            ["xlsx", "csv"]
        );
        if (
            path is not null
            && await RunAsync(T.BusyExporting, s => s.Run(x => x.Service.Export(path)))
        )
        {
            Report(() => F(T.Exported, path));
            await ReloadAsync();
        }
    }

    [RelayCommand(CanExecute = nameof(CanUseArchive))]
    private async Task BackupAsync()
    {
        var path = await Dialogs.PickSaveFileAsync(T.DialogBackup, T.BackupFileName, ["zip"]);
        if (
            path is not null
            && await RunAsync(T.BusyBackingUp, s => s.Run(x => x.Store.Backup(path)))
        )
        {
            Report(() => F(T.BackedUp, path));
        }
    }

    /// <summary>
    /// Restores a backup (S28, D42): choose the backup, which is checked at once; choose the
    /// folder, a new or empty one or an archive, which is replaced only after the user
    /// confirmed and is kept as a safety copy; restore (the library stages, checks and swaps,
    /// so nothing is half done); open the restored archive. If the open archive is the one
    /// replaced, it is closed first and opened again if the restore fails.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task RestoreAsync()
    {
        var zip = await Dialogs.PickOpenFileAsync(T.DialogRestore, T.DialogRestoreFilter, ["zip"]);
        if (zip is null)
        {
            return;
        }

        BackupInfo backup;
        try
        {
            backup = await BusyAsync(T.BusyCheckingBackup, () => ArchiveStore.VerifyBackup(zip));
        }
        catch (Exception e)
        {
            Report(() => F(T.RestoreFailed, DescribeRestore(e, zip)));
            return;
        }

        if (await Dialogs.PickFolderAsync(T.DialogRestoreTarget) is not { } folder)
        {
            return;
        }

        RestoreTarget target;
        try
        {
            target = await BusyAsync(T.BusyCheckingBackup, () =>
                ArchiveStore.InspectTarget(folder)
            );
        }
        catch (Exception e)
        {
            Report(() => F(T.RestoreFailed, DescribeRestore(e, zip)));
            return;
        }

        if (target.Kind == RestoreTargetKind.Other)
        {
            Report(() => F(T.RestoreFailed, F(T.RestoreTargetNotEmpty, target.Root)));
            return;
        }

        var replace = target.Kind == RestoreTargetKind.Archive;
        if (
            replace
            && !await Dialogs.ConfirmAsync(
                new Confirmation(
                    T.RestoreConfirmTitle,
                    F(
                        T.RestoreConfirmText,
                        target.Root,
                        target.Documents is { } n ? P(T.DocumentCount, n) : T.DocumentCountUnknown,
                        Path.GetFileName(zip),
                        P(T.DocumentCount, backup.Documents)
                    ),
                    T.RestoreReplace,
                    T.Cancel
                )
            )
        )
        {
            Report(() => T.RestoreCancelled);
            return;
        }

        // The open archive cannot be moved aside while its database is open.
        var wasOpen = Session is { } open && SamePath(open.Root, target.Root);
        if (wasOpen)
        {
            Session!.Dispose();
            Session = null;
            Documents = [];
        }

        string? safety;
        try
        {
            safety = await BusyAsync(T.BusyRestoring, () =>
            {
                using var result = ArchiveStore.Restore(zip, target.Root, replace);
                return result.SafetyCopy;
            });
        }
        catch (Exception e)
        {
            if (wasOpen)
            {
                await OpenAsync(target.Root);
            }

            Report(() => F(T.RestoreFailed, DescribeRestore(e, zip)));
            return;
        }

        await OpenAsync(target.Root);
        if (Session is not null)
        {
            var count = backup.Documents;
            Report(() =>
            {
                var restored = F(
                    T.Restored,
                    Path.GetFileName(zip),
                    P(T.DocumentCount, count),
                    target.Root
                );
                return safety is null ? restored : F(T.RestoredSafetyCopy, restored, safety);
            });
        }
    }

    /// <summary>Runs <paramref name="work"/> on a worker thread with the busy indicator.</summary>
    private async Task<TResult> BusyAsync<TResult>(string busyText, Func<TResult> work)
    {
        IsBusy = true;
        BusyText = busyText;
        try
        {
            return await Task.Run(work);
        }
        finally
        {
            IsBusy = false;
            BusyText = "";
        }
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal
        );

    /// <summary>Why a restore was refused, in the interface language; other errors as <see cref="Describe"/>.</summary>
    public static string DescribeRestore(Exception e, string zipPath) =>
        e switch
        {
            BackupException { Problem: BackupProblem.NotABackup } => Localizer.Format(
                T.BackupNotABackup,
                Path.GetFileName(zipPath)
            ),
            BackupException { Problem: BackupProblem.NewerVersion } b => Localizer.Format(
                T.BackupNewerVersion,
                b.BackupVersion,
                b.KnownVersion
            ),
            BackupException { Problem: BackupProblem.DamagedDatabase } => T.BackupDamagedDatabase,
            BackupException { Problem: BackupProblem.DamagedOriginal } b => Localizer.Format(
                T.BackupDamagedOriginal,
                b.DocumentId
            ),
            BackupException { Problem: BackupProblem.TargetNotEmpty, Folder: { } folder } =>
                Localizer.Format(T.RestoreTargetNotEmpty, folder),
            _ => Describe(e),
        };

    public void Dispose()
    {
        Localizer.Current.PropertyChanged -= OnLanguageChanged;
        Session?.Dispose();
        Session = null;
    }
}

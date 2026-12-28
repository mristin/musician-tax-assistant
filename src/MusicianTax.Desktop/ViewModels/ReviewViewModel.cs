using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicianTax.Archive;
using MusicianTax.Desktop.Services;
using MusicianTax.Extraction;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>A class the user can choose for a document.</summary>
public sealed class ClassOption(string key) : ViewModelBase
{
    public string Key { get; } = key;

    public string Label => Display.Class(Key);

    public void Relocalize() => OnPropertyChanged(nameof(Label));
}

/// <summary>
/// The review queue (DESIGN.md §7.9.3): unreviewed documents by calibrated risk, riskiest
/// first; the selected document drawn next to its extracted fields, which can be corrected.
/// Confirming saves the corrections, marks the document reviewed and teaches its template.
/// </summary>
public sealed partial class ReviewViewModel(IWorkspace workspace) : ViewModelBase
{
    private IReadOnlyList<DocumentRow> _rows = [];

    [ObservableProperty]
    private bool _showReviewed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDocument))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextCommand))]
    private QueueItemViewModel? _selected;

    [ObservableProperty]
    private FieldViewModel? _selectedField;

    [ObservableProperty]
    private string _title = "";

    [ObservableProperty]
    private string _summary = "";

    [ObservableProperty]
    private string _riskText = "";

    [ObservableProperty]
    private string _tablesText = "";

    [ObservableProperty]
    private string _noPreview = "";

    [ObservableProperty]
    private IReadOnlyList<string> _reasons = [];

    /// <summary>The class of the selected document; choosing another one extracts its fields again.</summary>
    [ObservableProperty]
    private ClassOption? _selectedClass;

    /// <summary>Set while a document is put on screen, so that showing its class does not change it.</summary>
    private bool _showing;

    public IReadOnlyList<ClassOption> ClassOptions { get; } =
    [.. ArchiveService.Classes.Select(c => new ClassOption(c))];

    /// <summary>Unreviewed documents by risk, then (if shown) reviewed ones.</summary>
    public ObservableCollection<QueueItemViewModel> Queue { get; } = [];

    public ObservableCollection<PageViewModel> Pages { get; } = [];

    public ObservableCollection<FieldViewModel> Fields { get; } = [];

    public bool HasDocument => Selected is not null;

    public int OpenCount => _rows.Count(r => !r.Reviewed);

    public string QueueTitle => F(T.TabReview, OpenCount, _rows.Count);

    /// <summary>Builds every text again in the current language; edits in the fields are kept.</summary>
    public void Relocalize()
    {
        OnPropertyChanged(nameof(QueueTitle));
        foreach (var option in ClassOptions)
        {
            option.Relocalize();
        }

        foreach (var item in Queue)
        {
            item.Relocalize();
        }

        foreach (var field in Fields)
        {
            field.Relocalize();
        }

        if (_shown is { } shown)
        {
            ShowTexts(shown);
        }
    }

    /// <summary>Takes the documents as read; keeps (or sets) the selection.</summary>
    public void SetDocuments(IReadOnlyList<DocumentRow> rows, long? select = null)
    {
        _rows = rows;
        var keep = select ?? Selected?.Id;
        RebuildQueue(keep);
        OnPropertyChanged(nameof(OpenCount));
        OnPropertyChanged(nameof(QueueTitle));
    }

    partial void OnShowReviewedChanged(bool value) => RebuildQueue(Selected?.Id);

    private void RebuildQueue(long? keep)
    {
        var items = _rows
            .Where(r => !r.Reviewed)
            .OrderByDescending(r => r.Risk)
            .ThenBy(r => r.Id)
            .Concat(ShowReviewed ? _rows.Where(r => r.Reviewed).OrderBy(r => r.Id) : [])
            .Select(r => new QueueItemViewModel(r))
            .ToList();
        Queue.Clear();
        foreach (var item in items)
        {
            Queue.Add(item);
        }

        Selected = items.FirstOrDefault(i => i.Id == keep) ?? items.FirstOrDefault();
    }

    partial void OnSelectedChanged(QueueItemViewModel? value) => _ = LoadAsync(value);

    partial void OnSelectedFieldChanged(FieldViewModel? oldValue, FieldViewModel? newValue)
    {
        oldValue?.IsSelected = false;
        newValue?.IsSelected = true;
        UpdateHighlights();
    }

    /// <summary>The document being loaded; a slower earlier load must not overwrite it.</summary>
    private long? _loading;

    /// <summary>Completes when the selected document is shown (for tests and screenshots).</summary>
    public Task Loaded { get; private set; } = Task.CompletedTask;

    private sealed record Detail(
        DocumentRow Row,
        IReadOnlyList<PageImage> Pages,
        FieldConfidences Confidence,
        double? AcceptThreshold
    );

    private Task LoadAsync(QueueItemViewModel? item)
    {
        Loaded = LoadCoreAsync(item);
        return Loaded;
    }

    private async Task LoadCoreAsync(QueueItemViewModel? item)
    {
        _loading = item?.Id;
        if (item is null || workspace.Session is not { } session)
        {
            Clear();
            return;
        }

        Detail detail;
        try
        {
            detail = await session.Run(s =>
            {
                var row = s.Store.Document(item.Id)!;
                var pages = PageRenderer.Render(
                    File.ReadAllBytes(s.Store.FullPath(row.StoredPath))
                );
                return new Detail(
                    row,
                    pages,
                    s.Service.FieldConfidence(row),
                    s.Service.AcceptThreshold
                );
            });
        }
        catch (Exception e)
        {
            workspace.Report(() => MainWindowViewModel.Describe(e));
            return;
        }

        if (_loading != item.Id)
        {
            return;
        }

        Show(detail);
    }

    private void Clear()
    {
        _shown = null;
        Pages.Clear();
        Fields.Clear();
        Title = Summary = RiskText = TablesText = NoPreview = "";
        Reasons = [];
    }

    private void Show(Detail detail)
    {
        _showing = true;
        try
        {
            ShowCore(detail);
        }
        finally
        {
            _showing = false;
        }
    }

    partial void OnSelectedClassChanged(ClassOption? value)
    {
        if (!_showing && value is not null && Selected is { } item)
        {
            _ = ChangeClassAsync(item.Id, value.Key);
        }
    }

    /// <summary>Sets the class of a document (the user's decision) and shows it again.</summary>
    public async Task ChangeClassAsync(long id, string cls)
    {
        if (
            await workspace.RunAsync(T.BusyChangingClass, s =>
                s.Run(x => x.Service.SetClass(id, cls))
            )
        )
        {
            workspace.Report(() => F(T.ClassChanged, id, Display.Class(cls)));
            await workspace.ReloadAsync(id);
            await Loaded;
        }
    }

    private void ShowCore(Detail detail)
    {
        var row = detail.Row;
        var classification = JsonSerializer.Deserialize<DocumentClassification>(
            row.ClassificationJson,
            Json.Compact
        )!;
        var checks = JsonSerializer.Deserialize<ConstraintReport>(
            row.ConstraintsJson,
            Json.Compact
        )!;
        var extraction = JsonSerializer.Deserialize<DocumentExtraction>(
            row.ExtractionJson,
            Json.Compact
        )!;
        Title = Path.GetFileName(row.NamedPath ?? row.OriginalName);
        SelectedClass = ClassOptions.FirstOrDefault(o => o.Key == row.Class);
        _shown = new Shown(
            detail,
            classification,
            [
                .. checks
                    .Checks.Where(c => c.Status == CheckStatus.Violated)
                    .Select(c => "check:" + c.Name),
                .. classification.Review.Concat(extraction.Review).Distinct(),
            ]
        );

        var fields = JsonSerializer.SerializeToNode(row.Fields, Json.Compact)!.AsObject();
        Fields.Clear();
        foreach (var (tag, _) in Tags.All.Where(t => Tags.IsHeader(t.Tag) && t.Tag != Tags.Outside))
        {
            var node = fields[tag];
            if ((string?)node?["state"] == FieldStates.NotApplicable)
            {
                continue;
            }

            Fields.Add(
                new FieldViewModel(
                    tag,
                    node,
                    !row.Reviewed && detail.Confidence.Values.TryGetValue(tag, out var c)
                        ? c
                        : null,
                    detail.Confidence.Calibrated,
                    detail.AcceptThreshold
                )
            );
        }

        Pages.Clear();
        foreach (var (page, i) in detail.Pages.Select((p, i) => (p, i)))
        {
            Pages.Add(new PageViewModel(i + 1, page));
        }

        ShowTexts(_shown);
        SelectedField = Fields.FirstOrDefault(x => x.NeedsAttention) ?? Fields.FirstOrDefault();
        UpdateHighlights();
    }

    /// <summary>The document on screen, with what its texts are built from.</summary>
    private sealed record Shown(
        Detail Detail,
        DocumentClassification Classification,
        IReadOnlyList<string> ReviewReasons
    );

    private Shown? _shown;

    /// <summary>The texts about the document on screen, in the current language.</summary>
    private void ShowTexts(Shown shown)
    {
        var (detail, classification, reasons) = shown;
        var row = detail.Row;
        Summary = string.Join(
            " · ",
            new[]
            {
                row.Class == "unknown"
                    ? F(
                        T.SummaryBestGuess,
                        Display.Class(
                            classification.FromEInvoice ? "invoice" : classification.ClassHead.Value
                        )
                    )
                    : "",
                Display.Subtype(classification.Subtype.Value),
                Display.Direction(row.Direction),
                classification.FromEInvoice ? T.SummaryEInvoice : "",
                F(T.SummaryOriginal, row.OriginalName),
            }.Where(s => s.Length > 0)
        );
        RiskText = row.Reviewed
            ? T.RiskReviewed
            : F(
                detail.Confidence.Calibrated ? T.RiskCalibrated : T.RiskUncalibrated,
                Display.Percent(row.Risk)
            );
        Reasons = row.Reviewed ? [] : [.. reasons.Select(Services.Reasons.Of)];
        var f = row.Fields;
        TablesText = string.Join(
            ", ",
            new[]
            {
                f.LineItems.Count > 0 ? P(T.TablesLineItems, f.LineItems.Count) : "",
                f.VatBreakdown.Count > 0 ? P(T.TablesVatRows, f.VatBreakdown.Count) : "",
                f.StatementLines.Count > 0 ? P(T.TablesStatementLines, f.StatementLines.Count) : "",
            }.Where(s => s.Length > 0)
        );
        NoPreview =
            detail.Pages.Count > 0 ? ""
            : classification.FromEInvoice ? T.NoPreviewEInvoice
            : T.NoPreview;
    }

    private void UpdateHighlights()
    {
        foreach (var page in Pages)
        {
            page.Highlights =
            [
                .. Fields
                    .Where(f => f.State != FieldStates.Absent)
                    .SelectMany(f =>
                        f.Evidence.Where(e => e.Page == page.Index)
                            .Select(e => new Highlight(e.Box, ReferenceEquals(f, SelectedField)))
                    )
                    .OrderBy(h => h.Current),
            ];
        }
    }

    private bool CanAct() => Selected is not null;

    /// <summary>Saves the corrections, marks the document reviewed and moves on to the next one.</summary>
    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task ConfirmAsync()
    {
        if (Selected is not { } item)
        {
            return;
        }

        var changes = Fields.Select(f => f.Change).OfType<(string, string)>().ToList();
        var next = NextAfter(item);
        var ok = await workspace.RunAsync(
            changes.Count == 0 ? T.BusyConfirming : T.BusySavingCorrections,
            s => s.Run(x => x.Service.Correct(item.Id, changes))
        );
        if (ok)
        {
            var count = changes.Count;
            workspace.Report(() =>
                count == 0 ? F(T.Confirmed, item.Id) : F(T.Corrected, item.Id, count)
            );
            await workspace.ReloadAsync(ShowReviewed ? item.Id : next?.Id);
        }
    }

    private QueueItemViewModel? NextAfter(QueueItemViewModel item)
    {
        var i = Queue.IndexOf(item);
        return Queue.Skip(i + 1).FirstOrDefault(q => !q.Reviewed)
            ?? Queue.Take(i).FirstOrDefault(q => !q.Reviewed);
    }

    /// <summary>The next document in the queue, without saving.</summary>
    [RelayCommand(CanExecute = nameof(CanAct))]
    private void Next()
    {
        if (Selected is { } item && Queue.Count > 1)
        {
            var i = Queue.IndexOf(item);
            Selected = Queue[(i + 1) % Queue.Count];
        }
    }

    [RelayCommand]
    private void Revert()
    {
        foreach (var f in Fields)
        {
            f.Revert();
        }
    }
}

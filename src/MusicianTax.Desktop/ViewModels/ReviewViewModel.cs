using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicianTax.Archive;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Extraction;
using MusicianTax.Schema;
using MusicianTax.Tax;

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
/// The line items (D43) can be edited, added and deleted below the fields; they are saved
/// with the other corrections, as is the business share of an expense used privately too
/// (D48).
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

    /// <summary>Whether the document can have line items (an evidence class) or has some.</summary>
    [ObservableProperty]
    private bool _showLines;

    [ObservableProperty]
    private IReadOnlyList<string> _lineWarnings = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(LineErrorText))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private bool _hasLineErrors;

    /// <summary>Whether the document is an expense, which can have a business share (D48).</summary>
    [ObservableProperty]
    private bool _showBusinessShare;

    /// <summary>The business share in percent as typed; empty when none (all counts).</summary>
    [ObservableProperty]
    private string _businessShare = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BusinessShareError))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmCommand))]
    private bool _hasBusinessShareError;

    public string BusinessShareError => HasBusinessShareError ? T.BusinessShareError : "";

    partial void OnBusinessShareChanged(string value) =>
        HasBusinessShareError = !BusinessShares.Parse(value).Valid;

    /// <summary>Whether the business share was changed from the stored one.</summary>
    public bool BusinessShareChanged =>
        _shown is { } shown
        && ShowBusinessShare
        && BusinessShares.Parse(BusinessShare) is { Valid: true } input
        && input.Percent != shown.Detail.Row.BusinessShare;

    /// <summary>The line items of the selected document, as edited.</summary>
    public ObservableCollection<LineItemViewModel> Lines { get; } = [];

    /// <summary>The VAT rates a line can have: the German ones and none.</summary>
    public IReadOnlyList<LineOption> VatRateOptions { get; } =
    [
        new("19 %", () => Display.Percent(0.19)),
        new("7 %", () => Display.Percent(0.07)),
        new("0 %", () => Display.Percent(0)),
        new("", () => Localizer.Current.T.LineVatNone),
    ];

    /// <summary>The purposes a line can have; the first is the document's own.</summary>
    public IReadOnlyList<LineOption> PurposeOptions { get; } =
    [
        new(null, () => Localizer.Current.T.LinePurposeDocument),
        .. LineItemCorrections.Purposes.Select(p => new LineOption(p, () => Display.Purpose(p))),
    ];

    public bool HasNoLines => ShowLines && Lines.Count == 0;

    public string LineErrorText => HasLineErrors ? T.LineErrorsBlock : "";

    /// <summary>Whether a line was edited, added or deleted.</summary>
    public bool LinesChanged =>
        _shown is { } shown
        && (
            Lines.Count != shown.Detail.Row.Fields.LineItems.Count
            || Lines.Select((l, i) => l.Source != i || l.IsChanged).Any(c => c)
        );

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

        foreach (var option in VatRateOptions.Concat(PurposeOptions))
        {
            option.Relocalize();
        }

        foreach (var line in Lines)
        {
            line.Relocalize();
            foreach (var option in line.VatRates.Except(VatRateOptions))
            {
                option.Relocalize();
            }
        }

        if (_shown is { } shown)
        {
            ShowTexts(shown);
            CheckLines();
        }

        OnPropertyChanged(nameof(LineErrorText));
        OnPropertyChanged(nameof(BusinessShareError));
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
        SetLines([]);
        ShowLines = false;
        ShowBusinessShare = false;
        BusinessShare = "";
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

        var purposes = row.LinePurposes;
        SetLines([
            .. row.Fields.LineItems.Select(
                (l, i) =>
                    new LineItemViewModel(
                        i,
                        l,
                        purposes is not null && i < purposes.Count ? purposes[i] : null,
                        VatRateOptions,
                        PurposeOptions
                    )
            ),
        ]);
        ShowLines =
            TaxDraftBuilder.EvidenceClasses.Contains(row.Class) || row.Fields.LineItems.Count > 0;
        ShowBusinessShare =
            row.Direction == "expense" && TaxDraftBuilder.EvidenceClasses.Contains(row.Class);
        BusinessShare = BusinessShares.Text(row.BusinessShare);
        OnPropertyChanged(nameof(HasNoLines));

        Pages.Clear();
        foreach (var (page, i) in detail.Pages.Select((p, i) => (p, i)))
        {
            Pages.Add(new PageViewModel(i + 1, page));
        }

        ShowTexts(_shown);
        CheckLines();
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

    private bool CanConfirm() =>
        Selected is not null && !HasLineErrors && !(ShowBusinessShare && HasBusinessShareError);

    /// <summary>Replaces the lines on screen, following their edits.</summary>
    private void SetLines(IReadOnlyList<LineItemViewModel> lines)
    {
        foreach (var line in Lines)
        {
            line.PropertyChanged -= OnLineChanged;
        }

        Lines.Clear();
        foreach (var line in lines)
        {
            Lines.Add(line);
            line.PropertyChanged += OnLineChanged;
        }

        Renumber();
    }

    private void Renumber()
    {
        for (var i = 0; i < Lines.Count; i++)
        {
            Lines[i].Number = i + 1;
        }

        OnPropertyChanged(nameof(HasNoLines));
    }

    private void OnLineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (
            e.PropertyName
            is nameof(LineItemViewModel.Description)
                or nameof(LineItemViewModel.Quantity)
                or nameof(LineItemViewModel.UnitPrice)
                or nameof(LineItemViewModel.VatRate)
                or nameof(LineItemViewModel.LineTotal)
                or nameof(LineItemViewModel.Purpose)
        )
        {
            CheckLines();
        }
    }

    /// <summary>The lines as the correction would save them: errors per line and the doubts.</summary>
    private LineItemResult? CheckLines()
    {
        if (_shown is not { } shown)
        {
            LineWarnings = [];
            HasLineErrors = false;
            return null;
        }

        var row = shown.Detail.Row;
        var result = LineItemCorrections.Apply(
            row.Fields,
            row.LinePurposes,
            [.. Lines.Select(l => l.Input)]
        );
        foreach (var (line, i) in Lines.Select((l, i) => (l, i)))
        {
            line.Error = string.Join(
                "\n",
                result.Errors.Where(e => e.Line == i + 1).Select(LineError).Distinct()
            );
        }

        HasLineErrors = result.Errors.Count > 0;
        LineWarnings = [.. result.Warnings.Select(LineWarning)];
        return result;
    }

    private static string Column(string column) =>
        column switch
        {
            LineColumns.Description => T.LineDescription,
            LineColumns.Quantity => T.LineQuantity,
            LineColumns.UnitPrice => T.LineUnitPrice,
            LineColumns.VatRate => T.LineVatRate,
            LineColumns.LineTotal => T.LineTotal,
            _ => T.LinePurpose,
        };

    private static string LineError(LineItemError e) =>
        e.Code == "no_total" ? T.LineErrorNoTotal : F(T.LineErrorInvalid, Column(e.Column), e.Text);

    private static string LineWarning(LineItemWarning w)
    {
        static string M(Money? m) => m is { } x ? Display.Money(x) : "–";
        return w.Code switch
        {
            "line_product" => F(T.LineWarningProduct, w.Line, M(w.Expected), M(w.Value)),
            "lines_sum" => F(T.LineWarningSum, M(w.Value), M(w.Expected), M(w.Other)),
            "lines_vat" => F(T.LineWarningVat, M(w.Value), M(w.Expected)),
            _ => F(T.LineWarningNoTotal, w.Line),
        };
    }

    /// <summary>Adds an empty line at the end.</summary>
    [RelayCommand(CanExecute = nameof(CanAct))]
    private void AddLine()
    {
        var line = new LineItemViewModel(null, null, null, VatRateOptions, PurposeOptions);
        line.PropertyChanged += OnLineChanged;
        Lines.Add(line);
        Renumber();
        CheckLines();
    }

    /// <summary>Removes a line (saved only on confirming; undo brings it back).</summary>
    [RelayCommand]
    private void DeleteLine(LineItemViewModel? line)
    {
        if (line is not null && Lines.Remove(line))
        {
            line.PropertyChanged -= OnLineChanged;
            Renumber();
            CheckLines();
        }
    }

    /// <summary>Saves the corrections, marks the document reviewed and moves on to the next one.</summary>
    [RelayCommand(CanExecute = nameof(CanConfirm))]
    private async Task ConfirmAsync()
    {
        if (Selected is not { } item)
        {
            return;
        }

        var changes = Fields.Select(f => f.Change).OfType<(string, string)>().ToList();
        IReadOnlyList<LineItemInput>? lines = null;
        var lineChanges = 0;
        if (LinesChanged && CheckLines() is { } preview)
        {
            lines = [.. Lines.Select(l => l.Input)];
            lineChanges = preview.Changes.Count;
        }

        var share = BusinessShareChanged ? BusinessShare : null;
        var shareChanges = share is null ? 0 : 1;
        var next = NextAfter(item);
        var ok = await workspace.RunAsync(
            changes.Count + lineChanges + shareChanges == 0
                ? T.BusyConfirming
                : T.BusySavingCorrections,
            s => s.Run(x => x.Service.Correct(item.Id, changes, lines, share))
        );
        if (ok)
        {
            var count = changes.Count + lineChanges + shareChanges;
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

        if (_shown is { } shown)
        {
            var row = shown.Detail.Row;
            BusinessShare = BusinessShares.Text(row.BusinessShare);
            var kept = Lines.Where(l => !l.IsNew).ToDictionary(l => l.Source!.Value);
            var purposes = row.LinePurposes;
            SetLines([
                .. row.Fields.LineItems.Select(
                    (l, i) =>
                        kept.TryGetValue(i, out var line)
                            ? line
                            : new LineItemViewModel(
                                i,
                                l,
                                purposes is not null && i < purposes.Count ? purposes[i] : null,
                                VatRateOptions,
                                PurposeOptions
                            )
                ),
            ]);
            foreach (var line in Lines)
            {
                line.Revert();
            }

            CheckLines();
        }
    }
}

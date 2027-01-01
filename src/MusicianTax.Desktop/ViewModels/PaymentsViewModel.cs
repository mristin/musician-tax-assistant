using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using MusicianTax.Archive;
using MusicianTax.Desktop.Services;
using MusicianTax.Reconciliation;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>A document as one line of text: number, kind, party, date and amount.</summary>
public sealed record DocumentRef(long Id, string Text);

/// <summary>A statement line as one line of text.</summary>
public sealed record LineRef(string Date, string Amount, string Counterparty, string Reference)
{
    /// <summary>The line's full text for its tooltip (the line may be shortened).</summary>
    public string Tip => $"{Date}  {Amount}  {Counterparty} · {Reference}";
}

/// <summary>A matched transaction: its documents and the transfers that pay it.</summary>
public sealed record PaymentLinkRow(
    IReadOnlyList<DocumentRef> Documents,
    IReadOnlyList<LineRef> Lines,
    string Kind,
    string Score
)
{
    /// <summary>The score with its label, for example <c>score 0.9</c>.</summary>
    public string ScoreText =>
        Score.Length == 0
            ? ""
            : Localization.Localizer.Format(Localization.Localizer.Current.T.PaymentsScore, Score);
}

/// <summary>Reconciliation of the archive (DESIGN.md §7.8): documents ↔ payments on the bank statements.</summary>
public sealed partial class PaymentsViewModel(IWorkspace workspace) : ViewModelBase
{
    /// <summary>The summary line, built in the current language when shown.</summary>
    private Func<string> _summary = () => T.PaymentsOpenArchive;

    public string Summary => _summary();

    private void SetSummary(Func<string> summary)
    {
        _summary = summary;
        OnPropertyChanged(nameof(Summary));
    }

    /// <summary>Builds every text again in the current language.</summary>
    public void Relocalize()
    {
        if (Result is { } result)
        {
            Show(result);
        }

        OnPropertyChanged(nameof(Summary));
    }

    public ObservableCollection<PaymentLinkRow> Links { get; } = [];

    /// <summary>Evidence without a payment (each entry one transaction, possibly several copies).</summary>
    public ObservableCollection<PaymentLinkRow> Unpaid { get; } = [];

    public ObservableCollection<LineRef> UnmatchedLines { get; } = [];

    /// <summary>The last result (also used by the tax draft).</summary>
    public ArchiveReconciliation? Result { get; private set; }

    /// <summary>Counts runs, so that only the latest one is shown.</summary>
    private int _version;

    internal static DocumentRef Describe(DocumentRow d)
    {
        var f = d.Fields;
        var parts = new List<string>
        {
            "#" + d.Id.ToString(CultureInfo.InvariantCulture),
            Display.Class(d.Class),
        };
        var party =
            d.Direction == "income"
                ? (f.RecipientName as FieldValue<string>.Present)?.Value
                : (f.IssuerName as FieldValue<string>.Present)?.Value;
        if (party is not null)
        {
            parts.Add(party);
        }

        if (f.DocumentDate is FieldValue<DateOnly>.Present dt)
        {
            parts.Add(Display.Date(dt.Value));
        }

        if (f.GrossTotal is FieldValue<Money>.Present g)
        {
            parts.Add(Display.Money(g.Value));
        }

        return new DocumentRef(d.Id, string.Join(" · ", parts));
    }

    private static LineRef Line(StatementEntry l) =>
        new(
            l.Date is { } d ? Display.Date(d) : "–",
            l.Amount is { } a ? Display.Money(a) : "–",
            l.Counterparty ?? "",
            l.Reference ?? ""
        );

    /// <summary>Runs the reconciler over the archive.</summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        var version = ++_version;
        if (workspace.Session is not { } session)
        {
            return;
        }

        if (session.Models.Reconciler is null)
        {
            SetSummary(() => T.PaymentsNoReconciler);
            return;
        }

        ArchiveReconciliation? result = null;
        await workspace.RunAsync(T.BusyMatching, async s =>
            result = await s.Run(x =>
                ArchivePayments.Reconcile(x.Store.Documents(), x.Models.Reconciler!)
            )
        );
        if (result is null || version != _version)
        {
            return;
        }

        Result = result;
        Show(result);
        // Documents, not links or groups: a link may pay several documents (a combined
        // transfer) and an unpaid group may hold several copies of one transaction.
        var matched = result.Links.SelectMany(l => l.Documents).Distinct().Count();
        var unpaid = result.Unpaid.SelectMany(g => g).Distinct().Count();
        var unmatched = result.UnmatchedLines.Count;
        var statements = workspace.Documents.Count(d => d.Class == "bank_statement");
        SetSummary(() =>
            statements == 0
                ? T.PaymentsNoStatement
                : F(
                    T.PaymentsSummary,
                    P(T.PaymentsMatched, matched),
                    P(T.PaymentsUnpaid, unpaid),
                    P(T.PaymentsUnmatchedLines, unmatched),
                    P(T.PaymentsFromStatements, statements)
                )
        );
    }

    /// <summary>Fills the lists from <paramref name="result"/> in the current language.</summary>
    private void Show(ArchiveReconciliation result)
    {
        Links.Clear();
        Unpaid.Clear();
        UnmatchedLines.Clear();
        var byId = workspace.Documents.ToDictionary(d => d.Id);
        DocumentRef Ref(long id) =>
            byId.TryGetValue(id, out var d)
                ? Describe(d)
                : new DocumentRef(id, "#" + id.ToString(CultureInfo.InvariantCulture));
        foreach (var link in result.Links)
        {
            Links.Add(
                new PaymentLinkRow(
                    [.. link.Documents.Select(Ref)],
                    [.. link.Lines.Select(Line)],
                    Display.MatchKind(link.Kind),
                    Display.Decimal1(link.Score)
                )
            );
        }

        foreach (var group in result.Unpaid)
        {
            Unpaid.Add(new PaymentLinkRow([.. group.Select(Ref)], [], "", ""));
        }

        foreach (var line in result.UnmatchedLines)
        {
            UnmatchedLines.Add(Line(line));
        }
    }
}

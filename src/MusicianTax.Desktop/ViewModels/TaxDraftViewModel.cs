using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MusicianTax.Archive;
using MusicianTax.Desktop.Services;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.Desktop.ViewModels;

/// <summary>One position of the draft.</summary>
public sealed record TaxLineRow(string Label, string Net, string Vat, string Gross, int Documents);

/// <summary>Output or input VAT at one rate.</summary>
public sealed record VatLineRow(string Side, string Rate, string Net, string Vat);

/// <summary>A document left out, and why.</summary>
public sealed record ExclusionRow(string Document, string Reason);

/// <summary>
/// A tax draft (DESIGN.md §7.11) from the archive: always an unreviewed draft, never for
/// filing. By default only reviewed documents count, and payments found by reconciliation
/// date them. The draft itself (heading, positions, VAT table) is German in every interface
/// language, because it follows the German forms; the texts around it are translated, and so
/// are the rate words <c>mixed</c> and <c>unknown</c> in the VAT table.
/// </summary>
public sealed partial class TaxDraftViewModel(IWorkspace workspace, TaxMapping? mapping)
    : ViewModelBase
{
    [ObservableProperty]
    private bool _includeUnreviewed;

    [ObservableProperty]
    private bool _useReconciliation = true;

    [ObservableProperty]
    private string _heading = "ENTWURF – nicht zur Abgabe";

    [ObservableProperty]
    private string _mappingText = "";

    [ObservableProperty]
    private string _countsText = "";

    /// <summary>Whether the shown draft includes unreviewed documents and is dated by payments.</summary>
    private (bool Include, bool Reconcile) _shownWith;

    public ObservableCollection<TaxLineRow> Lines { get; } = [];

    public ObservableCollection<VatLineRow> Vat { get; } = [];

    public ObservableCollection<string> Warnings { get; } = [];

    public ObservableCollection<ExclusionRow> Excluded { get; } = [];

    public TaxDraft? Draft { get; private set; }

    /// <summary>Counts builds, so that only the latest one is shown.</summary>
    private int _version;

    partial void OnIncludeUnreviewedChanged(bool value) => _ = BuildAsync();

    partial void OnUseReconciliationChanged(bool value) => _ = BuildAsync();

    /// <summary>Builds every text around the draft again in the current language.</summary>
    public void Relocalize()
    {
        if (mapping is null)
        {
            MappingText = T.DraftNoMapping;
        }
        else if (Draft is { } draft)
        {
            Show(draft, _shownWith.Include, _shownWith.Reconcile);
        }
    }

    /// <summary>Builds the draft from the documents as last read.</summary>
    [RelayCommand]
    public async Task BuildAsync()
    {
        var version = ++_version;
        if (mapping is null)
        {
            MappingText = T.DraftNoMapping;
            return;
        }

        if (workspace.Session is not { } session)
        {
            return;
        }

        var include = IncludeUnreviewed;
        var reconcile = UseReconciliation && session.Models.Reconciler is not null;
        TaxDraft? draft = null;
        await workspace.RunAsync(T.BusyDraft, async s => draft = await s.Run(x =>
            {
                var docs = x.Store.Documents();
                var rec = reconcile ? ArchivePayments.Reconcile(docs, x.Models.Reconciler!) : null;
                return TaxDraftBuilder.Build(
                    mapping,
                    ArchivePayments.DraftItems(docs, rec, mapping.TaxYear),
                    include
                );
            }));
        if (draft is null || version != _version)
        {
            return;
        }

        Show(draft, include, reconcile);
    }

    /// <summary>Shows <paramref name="draft"/>, built with or without unreviewed documents and payments.</summary>
    internal void Show(TaxDraft draft, bool include, bool reconcile)
    {
        Draft = draft;
        _shownWith = (include, reconcile);
        Lines.Clear();
        Vat.Clear();
        Warnings.Clear();
        Excluded.Clear();
        Heading = $"ENTWURF – Steuerjahr {draft.TaxYear} – nicht zur Abgabe";
        MappingText = F(
            T.DraftMapping,
            draft.MappingId,
            draft.MappingVersion,
            Display.MappingStatus(draft.MappingStatus)
        );
        foreach (var l in draft.Lines)
        {
            Lines.Add(
                new TaxLineRow(
                    l.Label,
                    Display.GermanEur(l.Net),
                    Display.GermanEur(l.Vat),
                    Display.GermanEur(l.Gross),
                    l.Documents.Count
                )
            );
        }

        foreach (var v in draft.Vat)
        {
            Vat.Add(
                new VatLineRow(
                    v.Side == "output" ? "Umsatzsteuer" : "Vorsteuer",
                    Display.DraftRate(v.Rate),
                    Display.GermanEur(v.Net),
                    Display.GermanEur(v.Vat)
                )
            );
        }

        foreach (var w in draft.Warnings)
        {
            Warnings.Add(Reasons.Warning(w));
        }

        var byId = workspace.Documents.ToDictionary(d =>
            d.Id.ToString(CultureInfo.InvariantCulture)
        );
        foreach (var e in draft.Excluded)
        {
            Excluded.Add(
                new ExclusionRow(
                    byId.TryGetValue(e.Document, out var d)
                        ? PaymentsViewModel.Describe(d).Text
                        : "#" + e.Document,
                    Reasons.Exclusion(e.Reason)
                )
            );
        }

        var counted = draft.Lines.SelectMany(l => l.Documents).Distinct().Count();
        var counts = F(
            include ? T.DraftCountsUnreviewed : T.DraftCountsReviewed,
            P(T.DraftCounted, counted),
            draft.Excluded.Count
        );
        CountsText = F(reconcile ? T.DraftDatedByPayments : T.DraftDatedByDocument, counts);
    }

    /// <summary>Saves the draft as Markdown or JSON.</summary>
    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Draft is not { } draft)
        {
            return;
        }

        var path = await workspace.Dialogs.PickSaveFileAsync(
            T.DialogSaveDraft,
            $"steuer-entwurf-{draft.TaxYear}.md",
            ["md", "json"]
        );
        if (path is null)
        {
            return;
        }

        var saved = await workspace.RunAsync(T.BusySavingDraft, _ =>
            path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
                ? File.WriteAllBytesAsync(path, Json.ToBytes(draft))
                : File.WriteAllTextAsync(path, TaxDraftBuilder.ToMarkdown(draft))
        );
        if (saved)
        {
            workspace.Report(() => F(T.DraftSaved, path));
        }
    }
}

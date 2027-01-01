using System.Globalization;
using MusicianTax.Archive;
using MusicianTax.Evaluation;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax tax</c> commands (DESIGN.md §7.11.4).</summary>
internal static class TaxCommands
{
    private static string Mapping(Args a) =>
        a.Optional("--mapping") ?? ModelPaths.MappingNextTo(Program.ModelsDir());

    /// <summary>
    /// A draft from an archive: reviewed documents only, unless --include-unreviewed. With
    /// --reconcile, payments found on the archive's bank statements date the documents and
    /// copies of one transaction count once.
    /// </summary>
    public static int Draft(Args a)
    {
        using var store = ArchiveStore.Open(a.Positional(0));
        var mapping = Json.Read<TaxMapping>(Mapping(a));
        var documents = store.Documents();
        ArchiveReconciliation? reconciliation = null;
        if (a.Flag("--reconcile"))
        {
            var reconciler = Json.Read<MusicianTax.Reconciliation.ReconcilerModel>(
                Path.Combine(ArchiveCommands.Paths(a).Reconciler, "model.json")
            );
            reconciliation = ArchivePayments.Reconcile(documents, reconciler);
        }

        var items = ArchivePayments.DraftItems(documents, reconciliation, mapping.TaxYear);
        var ratesPath = a.Optional("--rates");
        var rates = ratesPath is not null
            ? new ExchangeRateTable(Json.Read<ExchangeRateSet>(ratesPath))
            : null;
        var draft = TaxDraftBuilder.Build(mapping, items, a.Flag("--include-unreviewed"), rates);
        if (a.Optional("--out") is { } outPath)
        {
            File.WriteAllBytes(outPath, Json.ToBytes(draft));
        }

        Console.Write(TaxDraftBuilder.ToMarkdown(draft));
        return 0;
    }

    public static int Eval(Args a)
    {
        var dir = a.Positional(0);
        var models = Program.ModelsDir();
        var request = new TaxRequest
        {
            DatasetDir = dir,
            IngestedDir = a.Required("--ingested"),
            ClassifierDir = a.Optional("--classifier") ?? Path.Combine(models, "doc-classifier"),
            ExtractorDir = a.Optional("--extractor") ?? Path.Combine(models, "field-extractor"),
            ReconcilerFile = Path.Combine(
                a.Optional("--reconciler") ?? Path.Combine(models, "reconciler"),
                "model.json"
            ),
            MappingFile = Mapping(a),
            Splits = a.Optional("--split") is { } s
                ? s.Split(',', StringSplitOptions.RemoveEmptyEntries)
                : [],
            Label = a.Optional("--label") ?? "model",
            DetailsFile = a.Optional("--details"),
            Threads = a.Optional("--threads") is { } t
                ? int.Parse(t, CultureInfo.InvariantCulture)
                : null,
        };
        var r = TaxEvaluator.Run(request, msg =>
        {
            lock (Console.Error)
            {
                Console.Error.Write("\r" + msg + "   ");
            }
        });
        Console.Error.WriteLine();
        r.Write(dir);
        Console.Write(r.ToMarkdown());
        return 0;
    }
}

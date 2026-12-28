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
        a.Optional("--mapping")
        ?? Path.Combine(Program.FindRoot(), "mappings", "de", "euer-2026.json");

    /// <summary>A draft from an archive: reviewed documents only, unless --include-unreviewed.</summary>
    public static int Draft(Args a)
    {
        using var store = ArchiveStore.Open(a.Positional(0));
        var mapping = Json.Read<TaxMapping>(Mapping(a));
        var items = store
            .Documents()
            .Where(d => TaxEvaluator.Classes.Contains(d.Class))
            .Select(d =>
            {
                var c = System.Text.Json.JsonSerializer.Deserialize<DocumentClassification>(
                    d.ClassificationJson,
                    Json.Compact
                )!;
                var f = d.Fields;
                return new DraftItem(
                    d.Id.ToString(CultureInfo.InvariantCulture),
                    d.Direction,
                    c.Purpose?.Value,
                    f.DocumentDate is FieldValue<DateOnly>.Present dt ? dt.Value : null,
                    null,
                    f.NetTotal is FieldValue<Money>.Present n ? n.Value : null,
                    f.VatTotal is FieldValue<Money>.Present v ? v.Value : null,
                    f.GrossTotal is FieldValue<Money>.Present g ? g.Value : null,
                    d.Reviewed,
                    d.Sha256,
                    Reverses: Subtypes.Reverses(c.Subtype.Value)
                );
            })
            .ToList();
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
        var root = Program.FindRoot();
        var request = new TaxRequest
        {
            DatasetDir = dir,
            IngestedDir = a.Required("--ingested"),
            ClassifierDir = a.Optional("--classifier")
                ?? Path.Combine(root, "models", "doc-classifier"),
            ExtractorDir = a.Optional("--extractor")
                ?? Path.Combine(root, "models", "field-extractor"),
            ReconcilerFile = Path.Combine(
                a.Optional("--reconciler") ?? Path.Combine(root, "models", "reconciler"),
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

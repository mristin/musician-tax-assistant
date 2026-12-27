using System.Text.Json.Nodes;
using MusicianTax.Schema;

namespace MusicianTax.Features;

/// <summary>The truth of one document for every classification head, with its strata.</summary>
public sealed record DocumentLabels
{
    public required string DocumentId { get; init; }

    public required string WorldId { get; init; }

    public required string Split { get; init; }

    public required string Kind { get; init; }

    /// <summary><c>none</c>, <c>light</c>, <c>medium</c> or <c>severe</c>.</summary>
    public required string Severity { get; init; }

    public required string Family { get; init; }

    public required string Class { get; init; }

    public required string Subtype { get; init; }

    /// <summary>Null where no single purpose applies (statements, out of scope).</summary>
    public string? Purpose { get; init; }

    public string? Direction { get; init; }

    /// <summary>The printed VAT statement, <c>none</c>, or null where not scored.</summary>
    public string? VatStatement { get; init; }
}

/// <summary>Reads the labels and user profiles of a synthetic dataset.</summary>
public sealed class DatasetLabels
{
    private DatasetLabels(
        IReadOnlyList<DocumentRecord> documents,
        IReadOnlyDictionary<string, DocumentLabels> labels,
        IReadOnlyDictionary<string, UserProfile> profiles
    )
    {
        Documents = documents;
        Labels = labels;
        ProfilesByWorld = profiles;
    }

    /// <summary>Documents sorted by ID.</summary>
    public IReadOnlyList<DocumentRecord> Documents { get; }

    public IReadOnlyDictionary<string, DocumentLabels> Labels { get; }

    /// <summary>The musician of each world as the user profile.</summary>
    public IReadOnlyDictionary<string, UserProfile> ProfilesByWorld { get; }

    public static DatasetLabels Load(string datasetDir, IReadOnlyCollection<string>? splits = null)
    {
        var docs = Json.ReadJsonLines<DocumentRecord>(Path.Combine(datasetDir, "documents.jsonl"))
            .Where(d => splits is null || splits.Count == 0 || splits.Contains(d.Split))
            .OrderBy(d => d.Id, StringComparer.Ordinal)
            .ToList();
        var transactions = Json.ReadJsonLines<EconomicTransaction>(
                Path.Combine(datasetDir, "transactions.jsonl")
            )
            .ToDictionary(t => t.Id, StringComparer.Ordinal);
        var parties = Json.ReadJsonLines<Party>(Path.Combine(datasetDir, "parties.jsonl"))
            .ToDictionary(p => p.Id, StringComparer.Ordinal);
        var worlds = JsonNode
            .Parse(File.ReadAllText(Path.Combine(datasetDir, "worlds.json")))!
            .AsArray();
        var profiles = new Dictionary<string, UserProfile>(StringComparer.Ordinal);
        foreach (var w in worlds)
        {
            var musician = (string?)w!["musician_id"];
            if (musician is not null && parties.TryGetValue(musician, out var party))
            {
                profiles[(string)w["id"]!] = UserProfile.From(party);
            }
        }

        var labels = new System.Collections.Concurrent.ConcurrentDictionary<string, DocumentLabels>(
            StringComparer.Ordinal
        );
        Parallel.ForEach(docs, d =>
        {
            var annotation = Json.Read<DocumentAnnotation>(
                Path.Combine(datasetDir, "annotations", d.Id + ".json")
            );
            labels[d.Id] = Of(d, annotation, transactions);
        });
        return new DatasetLabels(docs, labels, profiles);
    }

    internal static DocumentLabels Of(
        DocumentRecord d,
        DocumentAnnotation annotation,
        IReadOnlyDictionary<string, EconomicTransaction> transactions
    )
    {
        var txns = d.TransactionIds.Select(id => transactions[id]).ToList();
        string? purpose = null;
        string? direction = null;
        // Statements list many transactions; a cancellation lists the cancelled one too.
        if (d.Class != DocumentClass.BankStatement && txns.Count is 1 or 2)
        {
            var purposes = txns.Select(t => t.Purpose).Distinct().ToList();
            var directions = txns.Select(t => t.Direction).Distinct().ToList();
            purpose = purposes.Count == 1 ? Snake(purposes[0].ToString()) : null;
            direction = directions.Count == 1 ? Snake(directions[0].ToString()) : null;
        }
        else if (d.Class == DocumentClass.BankStatement)
        {
            direction = "neutral";
        }

        var vat = annotation.Fields.PrintedVatTreatment switch
        {
            FieldValue<string>.Present p => p.Value,
            FieldValue<string>.Absent => "none",
            _ => null,
        };
        return new DocumentLabels
        {
            DocumentId = d.Id,
            WorldId = d.WorldId,
            Split = d.Split,
            Kind = Snake(d.Kind.ToString()),
            Severity = d.Degradation is { } g ? Snake(g.Severity.ToString()) : "none",
            Family = d.Family,
            Class = Snake(d.Class.ToString()),
            Subtype = d.Subtype,
            Purpose = purpose,
            Direction = direction,
            VatStatement = vat,
        };
    }

    /// <summary>PascalCase → snake_case, as the JSON enums.</summary>
    public static string Snake(string pascal) =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(pascal);
}

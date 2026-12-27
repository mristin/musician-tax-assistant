using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Extraction;
using MusicianTax.Schema;

namespace MusicianTax.Archive;

/// <summary>
/// A user's correction of a header field (DESIGN.md §7.10.5): the typed text is parsed like
/// a printed value, and the words that show it are found on the page, so that the
/// correction carries evidence and can teach a template.
/// </summary>
public static class Corrections
{
    /// <summary>Parses <paramref name="text"/> as the value of <paramref name="field"/> (JSON), or null.</summary>
    public static JsonNode? Parse(string field, string text, Currency fallback)
    {
        var type = Tags.All.FirstOrDefault(t => t.Tag == field).Type;
        object? value = type switch
        {
            FieldType.Money => ValueParsers.Amount(text, fallback),
            FieldType.Date => ValueParsers.Dates(text) is { Count: 1 } d ? d[0] : null,
            FieldType.Iban => ValueParsers.IbanOf(text),
            FieldType.VatId => ValueParsers.VatIdOf(text),
            FieldType.TaxNumber => ValueParsers.TaxNumberOf(text),
            FieldType.Number => ValueParsers.Number(text),
            FieldType.Rate => ValueParsers.Rate(text),
            _ => ValueParsers.TextOf(text),
        };
        return value is null ? null : JsonSerializer.SerializeToNode(value, Json.Compact);
    }

    /// <summary>The first run of up to six words in a visual row whose text parses to the same value.</summary>
    public static EvidenceRef? Locate(WordGraph g, string field, JsonNode value, Currency fallback)
    {
        var canon = FieldCanon.Of(value);
        foreach (var row in g.Lines)
        {
            for (var start = 0; start < row.Length; start++)
            {
                for (var len = 1; len <= 6 && start + len <= row.Length; len++)
                {
                    var nodes = row[start..(start + len)];
                    var text = string.Join(" ", nodes.Select(i => g.Words[i].Text));
                    if (
                        Parse(field, text, fallback) is { } parsed
                        && FieldCanon.Of(parsed) == canon
                    )
                    {
                        var boxes = nodes.Select(i => g.Words[i].Box).ToList();
                        return new EvidenceRef(
                            g.Words[nodes[0]].Page,
                            new BBox(
                                boxes.Min(b => b.X0),
                                boxes.Min(b => b.Y0),
                                boxes.Max(b => b.X1),
                                boxes.Max(b => b.Y1)
                            ),
                            [.. nodes.Select(i => g.Words[i].Id)]
                        );
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Applies one correction: <c>absent</c> clears the field; anything else must parse.
    /// Returns the new fields and whether evidence was found on the page.
    /// </summary>
    public static (DocumentFields Fields, bool Located) Apply(
        DocumentFields fields,
        WordGraph graph,
        string field,
        string text
    )
    {
        if (!Tags.IsHeader(field) || Tags.Index(field) == 0)
        {
            throw new ArgumentException($"{field} is not a header field.");
        }

        var node = JsonSerializer.SerializeToNode(fields, Json.Compact)!.AsObject();
        if (text == FieldStates.Absent)
        {
            node[field] = new JsonObject { ["state"] = FieldStates.Absent };
            return (node.Deserialize<DocumentFields>(Json.Compact)!, false);
        }

        var value = Parse(field, text, Currency.Eur)
            ?? throw new ArgumentException($"\"{text}\" is not a valid {field}.");
        var evidence = Locate(graph, field, value, Currency.Eur);
        node[field] = new JsonObject
        {
            ["state"] = FieldStates.Present,
            ["value"] = value,
            ["visible_text"] = text,
            ["evidence"] = JsonSerializer.SerializeToNode<List<EvidenceRef>>(
                evidence is null ? [] : [evidence],
                Json.Compact
            ),
        };
        return (node.Deserialize<DocumentFields>(Json.Compact)!, evidence is not null);
    }
}

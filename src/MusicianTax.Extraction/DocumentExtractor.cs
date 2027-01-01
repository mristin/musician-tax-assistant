using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>
/// Reads the fields of a document (DESIGN.md §7.5): from the XML of an e-invoice, else with
/// the shipped tagger (or the rules) and the decoder.
/// </summary>
public sealed class DocumentExtractor(ExtractorModel? model)
{
    public const string RulesVersion = "m0-rules-1";

    public string ModelVersion => model?.Spec.ModelVersion ?? RulesVersion;

    /// <param name="doc">The ingested document.</param>
    /// <param name="cls">The class to assume (closed set: an out-of-scope document keeps its best class).</param>
    /// <param name="profile">The user's profile, if known.</param>
    /// <param name="adjustTags">
    /// Optional: changes the tag probabilities before decoding (a learned template,
    /// DESIGN.md §7.7); not used for e-invoices.
    /// </param>
    /// <param name="subtype"></param>
    public DocumentExtraction Extract(
        IngestedDocument doc,
        string cls,
        UserProfile? profile,
        Func<WordGraph, float[], float[]>? adjustTags = null,
        string? subtype = null
    )
    {
        if (doc.EInvoice is { } e)
        {
            var review = new List<string>();
            if (doc.Discrepancies.Count > 0)
            {
                review.Add("einvoice_discrepancies");
            }

            var fields = e.Fields;
            if (model is not null && doc.Words.Count > 0)
            {
                // Hybrid: the XML values are the result; the PDF only supplies evidence.
                var g = GraphBuilder.Build(doc, profile, cls, subtype);
                var (n, ed) = model.Score(g);
                var shown = Decoder.Decode(g, n, ed, doc.Words, null).Fields;
                fields = AttachEvidence(e.Fields, shown, review);
            }

            return new DocumentExtraction
            {
                ModelVersion = ModelVersion,
                SourceSha256 = doc.SourceSha256,
                Class = cls,
                Source = ExtractionSource.EInvoice,
                Fields = fields,
                Scores = new SortedDictionary<string, double>(StringComparer.Ordinal),
                Review = review,
            };
        }

        var graph = GraphBuilder.Build(doc, profile, cls, subtype);
        float[] nodes;
        float[]? edges = null;
        if (model is null)
        {
            nodes = RuleTagger.Tag(graph, cls);
        }
        else
        {
            (nodes, edges) = model.Score(graph);
        }

        if (adjustTags is not null)
        {
            nodes = adjustTags(graph, nodes);
        }

        var decoded = Decoder.Decode(graph, nodes, edges, doc.Words, model?.ApplicableTo(cls), cls);
        return new DocumentExtraction
        {
            ModelVersion = ModelVersion,
            SourceSha256 = doc.SourceSha256,
            Class = cls,
            Source = model is null ? ExtractionSource.Rules : ExtractionSource.Model,
            Fields = decoded.Fields,
            Scores = decoded.Scores,
            Review = decoded.Review,
            Alternatives = decoded.Alternatives,
        };
    }

    /// <summary>
    /// Copies the evidence of every present header value of <paramref name="shown"/> into
    /// the equal XML value; XML values the PDF does not show (as far as the tagger finds)
    /// are listed for review.
    /// </summary>
    internal static DocumentFields AttachEvidence(
        DocumentFields xml,
        DocumentFields shown,
        List<string> review
    )
    {
        var x = JsonSerializer.SerializeToNode(xml, Json.Compact)!.AsObject();
        var s = JsonSerializer.SerializeToNode(shown, Json.Compact)!.AsObject();
        foreach (var (key, value) in x.ToList())
        {
            if (value is not JsonObject xo || (string?)xo["state"] != FieldStates.Present)
            {
                continue;
            }

            if (
                s[key] is JsonObject so
                && (string?)so["state"] == FieldStates.Present
                && FieldCanon.Of(so["value"]) == FieldCanon.Of(xo["value"])
            )
            {
                xo["evidence"] = so["evidence"]!.DeepClone();
            }
            else
            {
                review.Add($"einvoice_value_not_located:{key}");
            }
        }

        return x.Deserialize<DocumentFields>(Json.Compact)!;
    }
}

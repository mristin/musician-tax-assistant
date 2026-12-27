using System.Text.RegularExpressions;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>The kind of value a field holds.</summary>
public enum FieldType
{
    Text,
    Date,
    Money,
    Iban,
    VatId,
    TaxNumber,
    Number,
    Rate,
}

/// <summary>The word tags (DESIGN.md §7.5.2) and what they mean.</summary>
public static class Tags
{
    public const string Outside = "O";

    /// <summary>Tables and the tag of the cell that starts a row.</summary>
    public static readonly IReadOnlyDictionary<string, string> Anchors = new Dictionary<
        string,
        string
    >(StringComparer.Ordinal)
    {
        ["line_items"] = "line_items[].line_total",
        ["vat_breakdown"] = "vat_breakdown[].vat",
        ["statement_lines"] = "statement_lines[].amount",
    };

    /// <summary>All tags with their value types; index 0 is <see cref="Outside"/>.</summary>
    public static readonly IReadOnlyList<(string Tag, FieldType Type)> All =
    [
        (Outside, FieldType.Text),
        ("document_number", FieldType.Text),
        ("document_date", FieldType.Date),
        ("service_period_start", FieldType.Date),
        ("service_period_end", FieldType.Date),
        ("due_date", FieldType.Date),
        ("issuer_name", FieldType.Text),
        ("issuer_vat_id", FieldType.VatId),
        ("issuer_tax_number", FieldType.TaxNumber),
        ("issuer_iban", FieldType.Iban),
        ("recipient_name", FieldType.Text),
        ("net_total", FieldType.Money),
        ("vat_total", FieldType.Money),
        ("gross_total", FieldType.Money),
        ("payment_reference", FieldType.Text),
        ("account_iban", FieldType.Iban),
        ("opening_balance", FieldType.Money),
        ("closing_balance", FieldType.Money),
        ("line_items[].description", FieldType.Text),
        ("line_items[].quantity", FieldType.Number),
        ("line_items[].unit_price", FieldType.Number),
        ("line_items[].vat_rate", FieldType.Rate),
        ("line_items[].line_total", FieldType.Money),
        ("vat_breakdown[].rate", FieldType.Rate),
        ("vat_breakdown[].net", FieldType.Money),
        ("vat_breakdown[].vat", FieldType.Money),
        ("vat_breakdown[].gross", FieldType.Money),
        ("statement_lines[].booking_date", FieldType.Date),
        ("statement_lines[].counterparty", FieldType.Text),
        ("statement_lines[].reference", FieldType.Text),
        ("statement_lines[].amount", FieldType.Money),
    ];

    public static readonly IReadOnlyList<string> Names = [.. All.Select(t => t.Tag)];

    private static readonly Dictionary<string, int> IndexOfTag = All.Select((t, i) => (t.Tag, i))
        .ToDictionary(p => p.Tag, p => p.i, StringComparer.Ordinal);

    public static int Index(string tag) => IndexOfTag.GetValueOrDefault(tag, 0);

    public static bool IsHeader(string tag) =>
        tag != Outside && !tag.Contains("[]", StringComparison.Ordinal);

    /// <summary>The table of a table tag (<c>line_items</c>), or null.</summary>
    public static string? TableOf(string tag)
    {
        var i = tag.IndexOf("[]", StringComparison.Ordinal);
        return i < 0 ? null : tag[..i];
    }

    /// <summary>The column of a table tag (<c>line_total</c>).</summary>
    public static string ColumnOf(string tag) =>
        tag[(tag.IndexOf("].", StringComparison.Ordinal) + 2)..];
}

/// <summary>The training targets of one document's graph.</summary>
/// <param name="Tags">Tag index per node.</param>
/// <param name="SameEntity">Per edge: both words show the same value.</param>
/// <param name="SameRow">Per edge: both words are cells of the same table row.</param>
public sealed record GraphLabels(int[] Tags, int[] SameEntity, int[] SameRow);

/// <summary>Aligns ingested words with annotation tokens (DESIGN.md §7.5.2).</summary>
public static partial class ExtractionLabels
{
    /// <summary>A word and a token are linked if the overlap covers this share of the smaller box.</summary>
    public const double LinkOverlap = 0.5;

    public static GraphLabels Of(WordGraph graph, DocumentAnnotation annotation)
    {
        var tokens = annotation
            .Tokens.Where(t =>
                t.Role == TokenRole.Value && t.FieldPath is not null && !t.IsSyntheticMarker
            )
            .GroupBy(t => t.Page)
            .ToDictionary(g => g.Key, g => g.ToList());
        var n = graph.Count;
        var tags = new int[n];
        var entity = new string?[n];
        var row = new string?[n];
        for (var i = 0; i < n; i++)
        {
            var w = graph.Words[i];
            if (!tokens.TryGetValue(w.Page, out var pageTokens))
            {
                continue;
            }

            TokenAnnotation? best = null;
            var bestArea = 0.0;
            foreach (var t in pageTokens)
            {
                var inter = w.Box.Intersect(t.Box);
                if (inter.X1 <= inter.X0 || inter.Y1 <= inter.Y0)
                {
                    continue;
                }

                var smaller = Math.Min(w.Box.Area, t.Box.Area);
                if (smaller <= 0 || inter.Area < LinkOverlap * smaller || inter.Area <= bestArea)
                {
                    continue;
                }

                best = t;
                bestArea = inter.Area;
            }

            if (best is null)
            {
                continue;
            }

            var tag = TagOf(best.FieldPath!);
            tags[i] = Tags.Index(tag);
            if (tags[i] == 0)
            {
                continue;
            }

            entity[i] = best.EntityId;
            var bracket = best.FieldPath!.IndexOf(']', StringComparison.Ordinal);
            row[i] = bracket > 0 ? best.FieldPath[..(bracket + 1)] : null;
        }

        var sameEntity = new int[graph.EdgeFrom.Length];
        var sameRow = new int[graph.EdgeFrom.Length];
        for (var e = 0; e < sameEntity.Length; e++)
        {
            var a = graph.EdgeFrom[e];
            var b = graph.EdgeTo[e];
            sameEntity[e] = entity[a] is { } ea && ea == entity[b] ? 1 : 0;
            sameRow[e] = row[a] is { } ra && ra == row[b] ? 1 : 0;
        }

        return new GraphLabels(tags, sameEntity, sameRow);
    }

    /// <summary>
    /// The tag of an annotation field path: indices removed; distractors (<c>#alt</c>,
    /// <c>#struck</c>) and fields outside the tag set are <see cref="Tags.Outside"/>.
    /// </summary>
    public static string TagOf(string fieldPath)
    {
        if (fieldPath.Contains('#', StringComparison.Ordinal))
        {
            return Tags.Outside;
        }

        var tag = Index().Replace(fieldPath, "[]");
        return Tags.Index(tag) == 0 ? Tags.Outside : tag;
    }

    [GeneratedRegex(@"\[\d+\]", RegexOptions.CultureInvariant)]
    private static partial Regex Index();
}

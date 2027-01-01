using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>The outcome of comparing one field.</summary>
/// <param name="Path">The field path with indices removed (<c>line_items[].line_total</c>).</param>
/// <param name="Correct">Whether the prediction has the expected state and value.</param>
public sealed record FieldOutcome(string Path, bool Correct);

/// <summary>
/// Compares predicted fields with the annotation's field states. Only fields that the
/// annotation has as <c>present</c> are scored; extra predicted values are not errors here
/// (the annotation of a hybrid describes its PDF, which may show less than its XML).
/// </summary>
public static class FieldComparer
{
    public static IReadOnlyList<FieldOutcome> Compare(
        DocumentFields expected,
        DocumentFields predicted
    )
    {
        var e = JsonSerializer.SerializeToNode(expected, Json.Compact)!;
        var p = JsonSerializer.SerializeToNode(predicted, Json.Compact)!;
        var result = new List<FieldOutcome>();
        Walk(e, p, "", result);
        return result;
    }

    private static void Walk(JsonNode? e, JsonNode? p, string path, List<FieldOutcome> result)
    {
        switch (e)
        {
            case JsonObject eo when eo.ContainsKey("state"):
                if ((string?)eo["state"] == FieldStates.Present)
                {
                    var ok =
                        p is JsonObject po
                        && (string?)po["state"] == FieldStates.Present
                        && ValuesEqual(eo["value"], po["value"]);
                    result.Add(new FieldOutcome(path, ok));
                }

                break;
            case JsonObject eo:
                foreach (var (key, value) in eo)
                {
                    Walk(
                        value,
                        (p as JsonObject)?[key],
                        path.Length == 0 ? key : $"{path}.{key}",
                        result
                    );
                }

                break;
            case JsonArray ea:
                for (var i = 0; i < ea.Count; i++)
                {
                    var pa = p as JsonArray;
                    Walk(ea[i], pa is not null && i < pa.Count ? pa[i] : null, path + "[]", result);
                }

                break;
        }
    }

    /// <summary>Deep equality where numbers compare by value (1.50 equals 1.5).</summary>
    private static bool ValuesEqual(JsonNode? a, JsonNode? b)
    {
        if (a is JsonValue va && b is JsonValue vb)
        {
            if (
                va.GetValueKind() == JsonValueKind.Number
                && vb.GetValueKind() == JsonValueKind.Number
            )
            {
                return va.GetValue<decimal>() == vb.GetValue<decimal>();
            }

            return JsonNode.DeepEquals(a, b);
        }

        if (a is JsonObject oa && b is JsonObject ob)
        {
            return oa.Count == ob.Count
                && oa.All(kv => ob.ContainsKey(kv.Key) && ValuesEqual(kv.Value, ob[kv.Key]));
        }

        if (a is JsonArray aa && b is JsonArray ab)
        {
            return aa.Count == ab.Count && aa.Zip(ab).All(z => ValuesEqual(z.First, z.Second));
        }

        return a is null && b is null;
    }
}

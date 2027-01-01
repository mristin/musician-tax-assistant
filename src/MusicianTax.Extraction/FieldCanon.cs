using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MusicianTax.Extraction;

/// <summary>Canonical text of a serialized field value, for comparing values.</summary>
public static class FieldCanon
{
    /// <summary>Strings with whitespace joined, numbers by value, objects by sorted keys.</summary>
    public static string? Of(JsonNode? node) =>
        node switch
        {
            null => null,
            JsonValue v when v.GetValueKind() == JsonValueKind.String => ValueParsers.Squash(
                v.GetValue<string>()
            ),
            JsonValue v when v.GetValueKind() == JsonValueKind.Number => v.GetValue<decimal>()
                .ToString("0.############", CultureInfo.InvariantCulture),
            JsonObject o => "{"
                + string.Join(
                    ",",
                    o.OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => kv.Key + "=" + Of(kv.Value))
                )
                + "}",
            _ => node.ToJsonString(),
        };
}

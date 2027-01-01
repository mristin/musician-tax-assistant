using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MusicianTax.Schema;

/// <summary>
/// The single JSON configuration of the project: snake_case names, enums as snake_case
/// strings, LF line endings on every platform, and non-ASCII letters written as is.
/// </summary>
public static class Json
{
    /// <summary>Indented options (annotations, manifests).</summary>
    public static JsonSerializerOptions Indented { get; } = Create(indented: true);

    /// <summary>Compact options (JSONL rows).</summary>
    public static JsonSerializerOptions Compact { get; } = Create(indented: false);

    /// <summary>Serialize to UTF-8 bytes with a trailing LF.</summary>
    public static byte[] ToBytes<T>(T value, bool indented = true)
    {
        var text = JsonSerializer.Serialize(value, indented ? Indented : Compact) + "\n";
        return Encoding.UTF8.GetBytes(text);
    }

    /// <summary>Serialize a JSONL file: one compact row per line.</summary>
    public static byte[] ToJsonLines<T>(IEnumerable<T> rows)
    {
        var sb = new StringBuilder();
        foreach (var row in rows)
        {
            sb.Append(JsonSerializer.Serialize(row, Compact)).Append('\n');
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    /// <summary>Read a JSONL file.</summary>
    public static List<T> ReadJsonLines<T>(string path) =>
        [
            .. File.ReadAllLines(path, Encoding.UTF8)
                .Where(l => l.Length > 0)
                .Select(l =>
                    JsonSerializer.Deserialize<T>(l, Compact)
                    ?? throw new JsonException($"Empty row in {path}")
                ),
        ];

    /// <summary>Read a JSON file.</summary>
    public static T Read<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(path, Encoding.UTF8), Indented)
        ?? throw new JsonException($"Empty JSON in {path}");

    private static JsonSerializerOptions Create(bool indented)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DictionaryKeyPolicy = null,
            WriteIndented = indented,
            IndentSize = 2,
            NewLine = "\n",
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            NumberHandling = JsonNumberHandling.Strict,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            AllowTrailingCommas = false,
        };
        options.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)
        );
        options.MakeReadOnly(populateMissingResolver: true);
        return options;
    }
}

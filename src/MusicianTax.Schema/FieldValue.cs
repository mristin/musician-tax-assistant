using System.Text.Json;
using System.Text.Json.Serialization;

namespace MusicianTax.Schema;

/// <summary>Why a printed value is not recoverable, or how well a token can be seen.</summary>
public enum Visibility
{
    Visible,
    PartiallyClipped,
    Clipped,
    Degraded,
}

/// <summary>Where a value is shown on a document: a page, a box and the tokens.</summary>
/// <param name="Page">The 1-based page number.</param>
/// <param name="Box">The union of the token boxes on that page.</param>
/// <param name="TokenIds">The tokens, in reading order.</param>
public sealed record EvidenceRef(int Page, BBox Box, IReadOnlyList<string> TokenIds);

/// <summary>One of several conflicting or unclear readings of a printed value.</summary>
public sealed record Candidate<T>(T Value, string VisibleText, IReadOnlyList<EvidenceRef> Evidence);

/// <summary>Discriminator names of the field states, as serialized.</summary>
public static class FieldStates
{
    public const string Present = "present";
    public const string Absent = "absent";
    public const string Illegible = "illegible";
    public const string Ambiguous = "ambiguous";
    public const string NotApplicable = "not_applicable";

    public static readonly IReadOnlyList<string> All =
    [
        Present,
        Absent,
        Illegible,
        Ambiguous,
        NotApplicable,
    ];
}

/// <summary>
/// The explicit state of an extractable field on a document. Unknown values are never
/// represented as zero or empty strings.
/// </summary>
[JsonConverter(typeof(FieldValueJsonConverterFactory))]
public abstract record FieldValue<T>
{
    private FieldValue() { }

    /// <summary>The serialized state name.</summary>
    public abstract string State { get; }

    /// <summary>The value is printed and readable.</summary>
    public sealed record Present(T Value, string VisibleText, IReadOnlyList<EvidenceRef> Evidence)
        : FieldValue<T>
    {
        public override string State => FieldStates.Present;
    }

    /// <summary>The value is not printed on this document.</summary>
    public sealed record Absent : FieldValue<T>
    {
        public override string State => FieldStates.Absent;
    }

    /// <summary>The value is printed, but cannot be recovered (clipped, degraded).</summary>
    public sealed record Illegible(IReadOnlyList<EvidenceRef> Evidence, Visibility Reason)
        : FieldValue<T>
    {
        public override string State => FieldStates.Illegible;
    }

    /// <summary>Several conflicting or unclear printed values.</summary>
    public sealed record Ambiguous(IReadOnlyList<Candidate<T>> Candidates) : FieldValue<T>
    {
        public override string State => FieldStates.Ambiguous;
    }

    /// <summary>The field makes no sense for this document type.</summary>
    public sealed record NotApplicable : FieldValue<T>
    {
        public override string State => FieldStates.NotApplicable;
    }

    /// <summary>The shared absent value.</summary>
    public static FieldValue<T> AbsentValue { get; } = new Absent();

    /// <summary>The shared not-applicable value.</summary>
    public static FieldValue<T> NotApplicableValue { get; } = new NotApplicable();

    /// <summary>All evidence of this state (empty for absent and not applicable).</summary>
    public IReadOnlyList<EvidenceRef> AllEvidence() =>
        this switch
        {
            Present p => p.Evidence,
            Illegible i => i.Evidence,
            Ambiguous a => [.. a.Candidates.SelectMany(c => c.Evidence)],
            _ => [],
        };
}

/// <summary>Creates converters for <see cref="FieldValue{T}"/>.</summary>
public sealed class FieldValueJsonConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) =>
        typeToConvert.IsGenericType
        && (
            typeToConvert.GetGenericTypeDefinition() == typeof(FieldValue<>)
            || typeToConvert.DeclaringType is { IsGenericType: true } d
                && d.GetGenericTypeDefinition() == typeof(FieldValue<>)
        );

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        var valueType = typeToConvert.GetGenericArguments()[0];
        return (JsonConverter)
            Activator.CreateInstance(typeof(FieldValueJsonConverter<>).MakeGenericType(valueType))!;
    }
}

/// <summary>Serializes a field state as <c>{"state": "present", "value": …, …}</c>.</summary>
public sealed class FieldValueJsonConverter<T> : JsonConverter<FieldValue<T>>
{
    public override bool CanConvert(Type typeToConvert) =>
        typeof(FieldValue<T>).IsAssignableFrom(typeToConvert);

    public override FieldValue<T> Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        var state = root.GetProperty("state").GetString();
        return state switch
        {
            FieldStates.Present => new FieldValue<T>.Present(
                root.GetProperty("value").Deserialize<T>(options)!,
                root.GetProperty("visible_text").GetString() ?? "",
                root.GetProperty("evidence").Deserialize<List<EvidenceRef>>(options) ?? []
            ),
            FieldStates.Absent => FieldValue<T>.AbsentValue,
            FieldStates.NotApplicable => FieldValue<T>.NotApplicableValue,
            FieldStates.Illegible => new FieldValue<T>.Illegible(
                root.GetProperty("evidence").Deserialize<List<EvidenceRef>>(options) ?? [],
                root.GetProperty("reason").Deserialize<Visibility>(options)
            ),
            FieldStates.Ambiguous => new FieldValue<T>.Ambiguous(
                root.GetProperty("candidates").Deserialize<List<Candidate<T>>>(options) ?? []
            ),
            _ => throw new JsonException($"Unknown field state: {state}"),
        };
    }

    public override void Write(
        Utf8JsonWriter writer,
        FieldValue<T> value,
        JsonSerializerOptions options
    )
    {
        writer.WriteStartObject();
        writer.WriteString("state", value.State);
        switch (value)
        {
            case FieldValue<T>.Present p:
                writer.WritePropertyName("value");
                JsonSerializer.Serialize(writer, p.Value, options);
                writer.WriteString("visible_text", p.VisibleText);
                writer.WritePropertyName("evidence");
                JsonSerializer.Serialize(writer, p.Evidence, options);
                break;
            case FieldValue<T>.Illegible i:
                writer.WritePropertyName("evidence");
                JsonSerializer.Serialize(writer, i.Evidence, options);
                writer.WritePropertyName("reason");
                JsonSerializer.Serialize(writer, i.Reason, options);
                break;
            case FieldValue<T>.Ambiguous a:
                writer.WritePropertyName("candidates");
                JsonSerializer.Serialize(writer, a.Candidates, options);
                break;
        }

        writer.WriteEndObject();
    }
}

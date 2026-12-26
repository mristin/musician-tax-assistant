using System.Text.Json;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class SerializationTests
{
    private static readonly EvidenceRef Evidence = new(
        1,
        new BBox(0.1, 0.1, 0.2, 0.12),
        ["d:p1:t0"]
    );

    public static TheoryData<FieldValue<Money>> States =>
        new()
        {
            new FieldValue<Money>.Present(new Money(27370, Currency.Eur), "273,70 €", [Evidence]),
            FieldValue<Money>.AbsentValue,
            new FieldValue<Money>.Illegible([Evidence], Visibility.Clipped),
            new FieldValue<Money>.Ambiguous([
                new Candidate<Money>(new Money(1, Currency.Eur), "0,01", [Evidence]),
            ]),
            FieldValue<Money>.NotApplicableValue,
        };

    [Theory]
    [MemberData(nameof(States))]
    public void Field_states_round_trip(FieldValue<Money> value)
    {
        var json = JsonSerializer.Serialize(value, Json.Compact);
        var back = JsonSerializer.Deserialize<FieldValue<Money>>(json, Json.Compact)!;
        Assert.Equal(value.State, back.State);
        Assert.Equal(json, JsonSerializer.Serialize(back, Json.Compact));
    }

    [Fact]
    public void Present_is_serialized_with_state_value_text_and_evidence()
    {
        FieldValue<Money> value = new FieldValue<Money>.Present(
            new Money(27370, Currency.Eur),
            "273,70 €",
            [Evidence]
        );
        var json = JsonSerializer.Serialize(value, Json.Compact);
        Assert.Equal(
            """{"state":"present","value":{"minor":27370,"currency":"EUR"},"visible_text":"273,70 €","evidence":[{"page":1,"box":{"x0":0.1,"y0":0.1,"x1":0.2,"y1":0.12},"token_ids":["d:p1:t0"]}]}""",
            json
        );
    }

    [Fact]
    public void Dates_and_enums_are_iso_and_snake_case()
    {
        var policy = new RoundingPolicy(RoundingMode.HalfEven, RoundingLevel.PerVatGroup);
        Assert.Equal(
            """{"mode":"half_even","level":"per_vat_group"}""",
            JsonSerializer.Serialize(policy, Json.Compact)
        );
        Assert.Equal(
            "\"2026-12-15\"",
            JsonSerializer.Serialize(new DateOnly(2026, 12, 15), Json.Compact)
        );
    }

    [Fact]
    public void Indented_output_uses_lf_only()
    {
        var bytes = Json.ToBytes(new RoundingPolicy(RoundingMode.HalfUp, RoundingLevel.PerLine));
        Assert.DoesNotContain((byte)'\r', bytes);
        Assert.Equal((byte)'\n', bytes[^1]);
    }

    [Fact]
    public void Unknown_properties_are_rejected() =>
        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<RoundingPolicy>(
                """{"mode":"half_up","level":"per_line","x":1}""",
                Json.Compact
            )
        );
}

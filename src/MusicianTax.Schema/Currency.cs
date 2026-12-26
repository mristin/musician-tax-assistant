using System.Text.Json;
using System.Text.Json.Serialization;

namespace MusicianTax.Schema;

/// <summary>An ISO 4217 currency with its minor-unit exponent (EUR 2, JPY 0, …).</summary>
[JsonConverter(typeof(CurrencyJsonConverter))]
public sealed record Currency
{
    public static readonly Currency Eur = new("EUR", 2);
    public static readonly Currency Chf = new("CHF", 2);
    public static readonly Currency Gbp = new("GBP", 2);
    public static readonly Currency Usd = new("USD", 2);
    public static readonly Currency Jpy = new("JPY", 0);

    private static readonly Dictionary<string, Currency> Known = new(StringComparer.Ordinal)
    {
        [Eur.Code] = Eur,
        [Chf.Code] = Chf,
        [Gbp.Code] = Gbp,
        [Usd.Code] = Usd,
        [Jpy.Code] = Jpy,
    };

    private Currency(string code, int exponent)
    {
        Code = code;
        Exponent = exponent;
    }

    /// <summary>The three-letter ISO 4217 code.</summary>
    public string Code { get; }

    /// <summary>The number of decimal digits of the minor unit.</summary>
    public int Exponent { get; }

    /// <summary>The factor between major and minor units (10^exponent).</summary>
    public long MinorPerMajor =>
        Exponent switch
        {
            0 => 1,
            2 => 100,
            3 => 1000,
            _ => (long)Math.Pow(10, Exponent),
        };

    /// <summary>All currencies the system knows, sorted by code.</summary>
    public static IReadOnlyList<Currency> All { get; } =
    [.. Known.Values.OrderBy(c => c.Code, StringComparer.Ordinal)];

    /// <summary>Look up a currency by its ISO code.</summary>
    /// <exception cref="ArgumentException">The code is unknown.</exception>
    public static Currency FromCode(string code) =>
        Known.TryGetValue(code, out var currency)
            ? currency
            : throw new ArgumentException($"Unknown currency code: {code}", nameof(code));

    public override string ToString() => Code;
}

/// <summary>Serializes a <see cref="Currency"/> as its ISO code.</summary>
public sealed class CurrencyJsonConverter : JsonConverter<Currency>
{
    public override Currency Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    ) =>
        Currency.FromCode(
            reader.GetString() ?? throw new JsonException("Expected a currency code.")
        );

    public override void Write(
        Utf8JsonWriter writer,
        Currency value,
        JsonSerializerOptions options
    ) => writer.WriteStringValue(value.Code);
}

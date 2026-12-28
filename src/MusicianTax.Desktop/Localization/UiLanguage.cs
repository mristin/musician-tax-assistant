using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MusicianTax.Desktop.Localization;

/// <summary>How one language writes numbers, amounts, percentages and dates (no ICU: fixed patterns).</summary>
public sealed record LanguageFormat
{
    /// <summary>The language code, the file name (<c>de</c>, <c>en</c>, <c>zh</c>, <c>hbs</c>, …).</summary>
    [JsonPropertyName("code")]
    public required string Code { get; init; }

    /// <summary>The language's own name (<c>Deutsch</c>, <c>Français</c>, <c>日本語</c>).</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    [JsonPropertyName("decimal_separator")]
    public required string DecimalSeparator { get; init; }

    [JsonPropertyName("group_separator")]
    public required string GroupSeparator { get; init; }

    /// <summary>A date pattern of <c>yyyy</c>, <c>MMM</c> (from <see cref="Months"/>), <c>MM</c>, <c>M</c>, <c>dd</c>, <c>d</c> and other characters as they are.</summary>
    [JsonPropertyName("date")]
    public required string Date { get; init; }

    /// <summary>Twelve month abbreviations for <c>MMM</c>.</summary>
    [JsonPropertyName("months")]
    public IReadOnlyList<string> Months { get; init; } = [];

    /// <summary>An amount in euros: <c>{0}</c> is the number, for example <c>{0} €</c>.</summary>
    [JsonPropertyName("money_eur")]
    public required string MoneyEur { get; init; }

    /// <summary>Another currency: <c>{0}</c> the number, <c>{1}</c> the currency code.</summary>
    [JsonPropertyName("money_other")]
    public required string MoneyOther { get; init; }

    /// <summary>A percentage: <c>{0}</c> is the number, for example <c>{0} %</c>.</summary>
    [JsonPropertyName("percent")]
    public required string Percent { get; init; }

    /// <summary>
    /// The writing direction, <c>ltr</c> (the default) or <c>rtl</c> (Arabic): a right-to-left
    /// language mirrors the window and isolates numbers, amounts, dates and inserted values.
    /// </summary>
    [JsonPropertyName("direction")]
    public string Direction { get; init; } = "ltr";

    /// <summary>Whether <see cref="Direction"/> is <c>rtl</c>.</summary>
    [JsonIgnore]
    public bool IsRightToLeft => Direction == "rtl";
}

/// <summary>An interface language: its formats and texts, read from <c>Languages/&lt;code&gt;.json</c>.</summary>
public sealed class UiLanguage
{
    private UiLanguage(LanguageFormat format, Texts texts)
    {
        Format = format;
        Texts = texts;
    }

    public string Code => Format.Code;

    /// <summary>The language's own name, the same in every interface language.</summary>
    public string Name => Format.Name;

    public LanguageFormat Format { get; }

    public Texts Texts { get; }

    public override string ToString() => Code;

    private sealed record LanguageFile
    {
        [JsonPropertyName("language")]
        public required LanguageFormat Language { get; init; }

        [JsonPropertyName("texts")]
        public required Dictionary<string, JsonElement> Texts { get; init; }
    }

    /// <summary>The raw file, for the completeness tests.</summary>
    public sealed record Catalogue(
        LanguageFormat Format,
        IReadOnlyDictionary<string, JsonElement> Texts
    );

    public static Catalogue ReadCatalogue(Stream json)
    {
        var file = JsonSerializer.Deserialize<LanguageFile>(json)
            ?? throw new InvalidDataException("Empty language file.");
        return new Catalogue(file.Language, file.Texts);
    }

    /// <summary>
    /// Reads a language file; a text it lacks (or gives in the wrong form) is taken from
    /// <paramref name="fallback"/> (English), so a partial translation still shows every text.
    /// </summary>
    public static UiLanguage Read(Stream json, UiLanguage? fallback)
    {
        var catalogue = ReadCatalogue(json);
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var p in TextProperties)
        {
            object? value = null;
            if (catalogue.Texts.TryGetValue(p.Name, out var element))
            {
                value =
                    p.PropertyType == typeof(PluralText)
                        ? element.ValueKind == JsonValueKind.Object
                            ? ReadPlural(element)
                            : null
                        : element.ValueKind == JsonValueKind.String
                            ? element.GetString()
                            : null;
            }

            value ??= fallback is null ? null : p.GetValue(fallback.Texts);
            if (value is not null)
            {
                values[p.Name] = value;
            }
        }

        var texts = new Texts();
        foreach (var p in TextProperties)
        {
            if (values.TryGetValue(p.Name, out var v))
            {
                p.SetValue(texts, v);
            }
        }

        return new UiLanguage(catalogue.Format, texts);
    }

    private static PluralText? ReadPlural(JsonElement element)
    {
        var forms = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var form in element.EnumerateObject())
        {
            if (form.Value.ValueKind == JsonValueKind.String)
            {
                forms[form.Name] = form.Value.GetString()!;
            }
        }

        // Russian and Polish have no "other" for whole numbers: their "many" is the fallback.
        if (!forms.ContainsKey("other") && forms.TryGetValue("many", out var many))
        {
            forms["other"] = many;
        }

        return forms.ContainsKey("other") ? new PluralText(forms) : null;
    }

    /// <summary>The keys: every public property of <see cref="Texts"/>.</summary>
    public static IReadOnlyList<PropertyInfo> TextProperties { get; } =
        typeof(Texts).GetProperties(BindingFlags.Public | BindingFlags.Instance);
}

/// <summary>The interface languages: every <c>Languages/*.json</c> embedded in the application.</summary>
public static class UiLanguages
{
    /// <summary>The order of the language lists; languages not named here follow by code.</summary>
    public static readonly IReadOnlyList<string> Order =
    [
        "de",
        "en",
        "fr",
        "it",
        "es",
        "ru",
        "pl",
        "zh",
        "ja",
        "ko",
        "hi",
        "tr",
        "hbs",
        "ar",
    ];

    private const string ResourcePrefix = "MusicianTax.Desktop.Languages.";

    public static IReadOnlyList<UiLanguage> All { get; } = Load();

    public static UiLanguage German => Get("de")!;

    public static UiLanguage English => Get("en")!;

    public static UiLanguage? Get(string code) => All.FirstOrDefault(l => l.Code == code);

    /// <summary>The codes of the embedded language files.</summary>
    public static IReadOnlyList<string> Codes() =>
        [
            .. typeof(UiLanguages)
                .Assembly.GetManifestResourceNames()
                .Where(n =>
                    n.StartsWith(ResourcePrefix, StringComparison.Ordinal)
                    && n.EndsWith(".json", StringComparison.Ordinal)
                )
                .Select(n => n[ResourcePrefix.Length..^".json".Length]),
        ];

    /// <summary>The embedded file of <paramref name="code"/>.</summary>
    public static Stream Open(string code) =>
        typeof(UiLanguages).Assembly.GetManifestResourceStream(ResourcePrefix + code + ".json")
        ?? throw new ArgumentException($"No language {code}.", nameof(code));

    private static List<UiLanguage> Load()
    {
        UiLanguage english;
        using (var s = Open("en"))
        {
            english = UiLanguage.Read(s, null);
        }

        var all = new List<UiLanguage> { english };
        foreach (var code in Codes().Where(c => c != "en"))
        {
            using var s = Open(code);
            all.Add(UiLanguage.Read(s, english));
        }

        return
        [
            .. all.OrderBy(l => Order.IndexOf(l.Code) is var i and >= 0 ? i : int.MaxValue)
                .ThenBy(l => l.Code, StringComparer.Ordinal),
        ];
    }

    private static int IndexOf(this IReadOnlyList<string> list, string value)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// The available language of a locale name such as <c>de_DE.UTF-8</c>, <c>en-GB</c>,
    /// <c>zh_CN</c> or <c>sr_RS@latin</c> (Bosnian, Croatian and Serbian map to <c>hbs</c>);
    /// null if none.
    /// </summary>
    public static UiLanguage? Parse(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return null;
        }

        var end = locale.Trim().IndexOfAny(['_', '-', '.', '@']);
        var code = (end < 0 ? locale.Trim() : locale.Trim()[..end]).ToLowerInvariant();
        code = code is "bs" or "hr" or "sr" or "sh" ? "hbs" : code;
        return Get(code);
    }
}

namespace MusicianTax.Desktop.Localization;

/// <summary>
/// A text with one form per plural category (<c>zero</c>, <c>one</c>, <c>two</c>, <c>few</c>,
/// <c>many</c>, <c>other</c>; CLDR names), for example <c>{"one": "{0} document", "other":
/// "{0} documents"}</c>. <c>other</c> is always there; a missing category falls back to it.
/// </summary>
public sealed class PluralText(IReadOnlyDictionary<string, string> forms)
{
    public static readonly PluralText Empty = new(
        new Dictionary<string, string> { ["other"] = "" }
    );

    public IReadOnlyDictionary<string, string> Forms { get; } = forms;

    /// <summary>The form of <paramref name="category"/>, else <c>other</c>.</summary>
    public string Form(string category) =>
        Forms.TryGetValue(category, out var form) ? form : Forms["other"];
}

/// <summary>
/// The plural category of a whole number per language, after the CLDR rules for integers.
/// Languages whose code is not listed use the English rule.
/// </summary>
public static class PluralRules
{
    /// <summary>The categories a language's texts must give for every plural text.</summary>
    public static IReadOnlyList<string> Categories(string code) =>
        Rule(code) switch
        {
            Kind.None => ["other"],
            Kind.Slavic => ["one", "few", "many"],
            Kind.SouthSlavic => ["one", "few", "other"],
            Kind.Polish => ["one", "few", "many"],
            Kind.Arabic => ["zero", "one", "two", "few", "many", "other"],
            _ => ["one", "other"],
        };

    public static string Category(string code, long n)
    {
        var abs = Math.Abs(n);
        var mod10 = abs % 10;
        var mod100 = abs % 100;
        var few = mod10 is >= 2 and <= 4 && mod100 is not (>= 12 and <= 14);
        return Rule(code) switch
        {
            Kind.None => "other",
            Kind.OneForZeroAndOne => abs <= 1 ? "one" : "other",
            Kind.Slavic => mod10 == 1 && mod100 != 11 ? "one"
            : few ? "few"
            : "many",
            Kind.SouthSlavic => mod10 == 1 && mod100 != 11 ? "one"
            : few ? "few"
            : "other",
            Kind.Polish => abs == 1 ? "one"
            : few ? "few"
            : "many",
            Kind.Arabic => abs switch
            {
                0 => "zero",
                1 => "one",
                2 => "two",
                _ when mod100 is >= 3 and <= 10 => "few",
                _ when mod100 is >= 11 and <= 99 => "many",
                _ => "other",
            },
            _ => abs == 1 ? "one" : "other",
        };
    }

    private enum Kind
    {
        /// <summary>English, German, Italian, Spanish, Turkish: 1 / other.</summary>
        OneOther,

        /// <summary>French, Hindi: 0 and 1 / other.</summary>
        OneForZeroAndOne,

        /// <summary>Chinese, Japanese, Korean: no plural forms.</summary>
        None,

        /// <summary>Russian: one / few / many.</summary>
        Slavic,

        /// <summary>Bosnian, Croatian, Serbian: one / few / other.</summary>
        SouthSlavic,

        /// <summary>Polish: one (only 1) / few / many.</summary>
        Polish,

        /// <summary>
        /// Arabic: zero (0), one (1), two (2), few (3–10, 103–110, …), many (11–99, 111–199,
        /// …) and other (100–102, 200–202, …).
        /// </summary>
        Arabic,
    }

    private static Kind Rule(string code) =>
        code switch
        {
            "fr" or "hi" => Kind.OneForZeroAndOne,
            "zh" or "ja" or "ko" => Kind.None,
            "ru" or "uk" => Kind.Slavic,
            "hbs" or "bs" or "hr" or "sr" => Kind.SouthSlavic,
            "pl" => Kind.Polish,
            "ar" => Kind.Arabic,
            _ => Kind.OneOther,
        };
}

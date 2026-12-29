using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Desktop.Views;

namespace MusicianTax.Desktop.Tests;

/// <summary>Interface languages: the catalogue, formats, the saved choice and switching at run time.</summary>
public sealed partial class LocalizationTests
{
    private static readonly IReadOnlyList<PropertyInfo> Keys = UiLanguage.TextProperties;

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();

    [GeneratedRegex(@"\{l:Tr\s+(\w+)\s*\}")]
    private static partial Regex XamlKey();

    [GeneratedRegex(@"\bT\.(\w+)\b")]
    private static partial Regex CodeKey();

    private static SortedSet<string> Placeholders(string text) =>
        new(Placeholder().Matches(text).Select(m => m.Value), StringComparer.Ordinal);

    private static UiLanguage.Catalogue Catalogue(string code)
    {
        using var s = UiLanguages.Open(code);
        return UiLanguage.ReadCatalogue(s);
    }

    [Fact]
    public void Every_language_file_is_embedded_and_offered()
    {
        var dir = Path.Combine(
            Repo.Root,
            "src",
            "MusicianTax.Desktop",
            "Localization",
            "Languages"
        );
        var files = Directory
            .GetFiles(dir, "*.json")
            .Select(f => Path.GetFileNameWithoutExtension(f)!)
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.Contains("de", files);
        Assert.Contains("en", files);
        Assert.Equal(files, UiLanguages.Codes().Order(StringComparer.Ordinal));
        Assert.Equal(files, UiLanguages.All.Select(l => l.Code).Order(StringComparer.Ordinal));
        Assert.Equal("de", UiLanguages.All[0].Code);
        Assert.Equal("en", UiLanguages.All[1].Code);
        Assert.Equal(files.Count, UiLanguages.All.Select(l => l.Name).Distinct().Count());
    }

    [Fact]
    public void Every_language_has_every_text_with_the_same_placeholders_and_its_plural_forms()
    {
        var english = Catalogue("en");
        var problems = new List<string>();
        foreach (var code in UiLanguages.Codes())
        {
            var c = Catalogue(code);
            if (c.Format.Code != code)
            {
                problems.Add($"{code}: language.code is {c.Format.Code}");
            }

            if (
                c.Format.Date.Contains("MMM", StringComparison.Ordinal)
                && c.Format.Months.Count != 12
            )
            {
                problems.Add($"{code}: the date uses MMM but months has not 12 names");
            }

            foreach (
                var (pattern, name) in new[]
                {
                    (c.Format.MoneyEur, "money_eur"),
                    (c.Format.MoneyOther, "money_other"),
                    (c.Format.Percent, "percent"),
                }
            )
            {
                if (!pattern.Contains("{0}", StringComparison.Ordinal))
                {
                    problems.Add($"{code}: {name} lacks {{0}}");
                }
            }

            foreach (var extra in c.Texts.Keys.Except(Keys.Select(k => k.Name)))
            {
                problems.Add($"{code}: unknown key {extra}");
            }

            foreach (var key in Keys)
            {
                if (!c.Texts.TryGetValue(key.Name, out var value))
                {
                    problems.Add($"{code}: missing {key.Name}");
                    continue;
                }

                var expected = english.Texts[key.Name];
                if (key.PropertyType == typeof(PluralText))
                {
                    if (value.ValueKind != JsonValueKind.Object)
                    {
                        problems.Add($"{code}: {key.Name} must be an object of plural forms");
                        continue;
                    }

                    var forms = value
                        .EnumerateObject()
                        .ToDictionary(f => f.Name, f => f.Value.GetString() ?? "");
                    var all = Placeholders(expected.GetProperty("other").GetString()!);
                    foreach (var category in PluralRules.Categories(code))
                    {
                        if (
                            !forms.TryGetValue(category, out var form)
                            || string.IsNullOrWhiteSpace(form)
                        )
                        {
                            problems.Add($"{code}: {key.Name} lacks the plural form {category}");
                        }
                    }

                    foreach (var (category, form) in forms)
                    {
                        // A form may leave out the count ("one document"), never add a placeholder.
                        if (!Placeholders(form).IsSubsetOf(all))
                        {
                            problems.Add(
                                $"{code}: {key.Name}.{category} has other placeholders than English"
                            );
                        }
                    }

                    if (
                        forms.TryGetValue("other", out var other)
                        && !Placeholders(other).SetEquals(all)
                    )
                    {
                        problems.Add(
                            $"{code}: {key.Name}.other must have the placeholders {string.Join(" ", all)}"
                        );
                    }
                }
                else if (
                    value.ValueKind != JsonValueKind.String
                    || string.IsNullOrWhiteSpace(value.GetString())
                )
                {
                    problems.Add($"{code}: {key.Name} must be a non-empty string");
                }
                else if (
                    !Placeholders(value.GetString()!).SetEquals(Placeholders(expected.GetString()!))
                )
                {
                    problems.Add($"{code}: {key.Name} has other placeholders than English");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));

        // German is a real translation: only names and codes may equal the English.
        var same = Keys.Where(k =>
                k.PropertyType == typeof(string)
                && (string)k.GetValue(UiLanguages.English.Texts)!
                    == (string)k.GetValue(UiLanguages.German.Texts)!
            )
            .ToList();
        Assert.True(same.Count < 5, string.Join(", ", same.Select(k => k.Name)));
    }

    [Fact]
    public void Plural_rules_pick_the_forms_of_each_language()
    {
        Assert.Equal("one", PluralRules.Category("de", 1));
        Assert.Equal("other", PluralRules.Category("de", 0));
        Assert.Equal("one", PluralRules.Category("fr", 0));
        Assert.Equal("other", PluralRules.Category("ja", 1));
        Assert.Equal(
            ["one", "few", "many", "many", "one", "few"],
            new long[] { 1, 3, 5, 11, 21, 22 }.Select(n => PluralRules.Category("ru", n))
        );
        Assert.Equal(
            ["one", "few", "many", "many", "few"],
            new long[] { 1, 2, 5, 21, 22 }.Select(n => PluralRules.Category("pl", n))
        );
        Assert.Equal(
            ["one", "few", "other", "one"],
            new long[] { 1, 4, 12, 31 }.Select(n => PluralRules.Category("hbs", n))
        );
        Assert.Equal(["one", "few", "many"], PluralRules.Categories("ru"));

        // Arabic: zero, one, two, few (n % 100 in 3..10), many (n % 100 in 11..99), other.
        Assert.Equal(
            [
                "zero",
                "one",
                "two",
                "few",
                "few",
                "many",
                "many",
                "other",
                "other",
                "other",
                "few",
                "many",
                "other",
                "few",
            ],
            new long[] { 0, 1, 2, 3, 10, 11, 99, 100, 101, 102, 103, 111, 1000, 1003 }.Select(n =>
                PluralRules.Category("ar", n)
            )
        );
        Assert.Equal(["zero", "one", "two", "few", "many", "other"], PluralRules.Categories("ar"));

        using (Lang.Use(UiLanguages.German))
        {
            Assert.Equal("1 Beleg", Localizer.Plural(UiLanguages.German.Texts.DocumentCount, 1));
            Assert.Equal("16 Belege", Localizer.Plural(UiLanguages.German.Texts.DocumentCount, 16));
        }

        Assert.Equal("1 document", Localizer.Plural(UiLanguages.English.Texts.DocumentCount, 1));

        using (Lang.Use(UiLanguages.Get("ru")!))
        {
            var ru = UiLanguages.Get("ru")!.Texts.DocumentCount;
            Assert.Equal("1 документ", Localizer.Plural(ru, 1));
            Assert.Equal("3 документа", Localizer.Plural(ru, 3));
            Assert.Equal("16 документов", Localizer.Plural(ru, 16));
        }

        var arabic = UiLanguages.Get("ar")!;
        using (Lang.Use(arabic))
        {
            var ar = arabic.Texts.DocumentCount;
            Assert.Equal("مستند واحد", Localizer.Plural(ar, 1));
            Assert.Equal("مستندان", Localizer.Plural(ar, 2));
            Assert.Equal("\u20683\u2069 مستندات", Localizer.Plural(ar, 3));
            Assert.Equal("\u206816\u2069 مستندًا", Localizer.Plural(ar, 16));
            Assert.Equal("\u2068100\u2069 مستند", Localizer.Plural(ar, 100));
        }

        // A plural text read from a language file is that language's, never the English
        // fallback (Russian and Polish give "many" instead of "other").
        var plurals = UiLanguage.TextProperties.Where(p => p.PropertyType == typeof(PluralText));
        foreach (var language in UiLanguages.All.Where(l => l.Code != "en"))
        {
            foreach (var p in plurals)
            {
                Assert.False(
                    ReferenceEquals(
                        p.GetValue(language.Texts),
                        p.GetValue(UiLanguages.English.Texts)
                    ),
                    $"{language.Code}.{p.Name} falls back to English"
                );
            }
        }
    }

    [Fact]
    public void Every_text_is_used_and_every_used_key_exists()
    {
        var src = Path.Combine(Repo.Root, "src", "MusicianTax.Desktop");
        var files = Directory
            .EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
            .Where(f =>
                !f.Contains(
                    $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal
                )
                && !f.Contains(
                    $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
                    StringComparison.Ordinal
                )
            )
            .ToList();
        var xaml = files
            .Where(f => f.EndsWith(".axaml", StringComparison.Ordinal))
            .SelectMany(f => XamlKey().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);
        var code = files
            .Where(f =>
                f.EndsWith(".cs", StringComparison.Ordinal)
                && !Path.GetFileName(f).StartsWith("Texts", StringComparison.Ordinal)
            )
            .SelectMany(f => CodeKey().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .ToHashSet(StringComparer.Ordinal);
        var names = Keys.Select(k => k.Name).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(xaml.Except(names));
        Assert.Empty(names.Except(xaml).Except(code));
    }

    [Fact]
    public void Dates_and_amounts_follow_the_language()
    {
        using (Lang.Use(UiLanguages.German))
        {
            Assert.Equal("28.03.2026", Display.Date(new DateOnly(2026, 3, 28)));
            Assert.Equal("1.234,56 €", Display.Money(1234.56m, "EUR"));
            Assert.Equal("-12,00 USD", Display.Money(-12m, "USD"));
            Assert.Equal("42 %", Display.Percent(0.42));
            Assert.Equal("0,9", Display.Decimal1(0.9));
            Assert.Equal("Rechnung", Display.Class("invoice"));
            Assert.Equal("Hotelrechnung", Display.Subtype("hotel_folio"));
            Assert.Equal("Klasse unsicher", Reasons.Of("low_margin:class"));
            Assert.Equal("Unsicher: Bruttobetrag", Reasons.Of("low_margin:gross_total"));
            Assert.Equal(
                "keine EÜR-Zeile für diesen Zweck: Vermittlungsprovision",
                Reasons.Exclusion("no position for booking_commission")
            );
            Assert.Equal(
                "keine EÜR-Zeile für diesen Zweck: Gagen",
                Reasons.Exclusion("no position for performance_fee")
            );
            Assert.Equal(
                "Angabe zur Umsatzsteuer: Kleinunternehmer, keine USt (§ 19 UStG)",
                Reasons.Of("vat_statement:small_business_no_vat")
            );
            Assert.Equal("derselbe Vorgang wie #7", Reasons.Exclusion("same transaction as 7"));
            Assert.Equal(
                "bezahlt oder datiert in 2025",
                Reasons.Exclusion("paid or dated in 2025")
            );
            Assert.Equal("28.12.2026 09:05:00 UTC", Display.Timestamp("2026-12-28T09:05:00Z"));
        }

        Assert.Equal("28 Mar 2026", Display.Date(new DateOnly(2026, 3, 28)));
        Assert.Equal("€1,234.56", Display.Money(1234.56m, "EUR"));
        Assert.Equal("-USD 12.00", Display.Money(-12m, "USD"));
        Assert.Equal("42%", Display.Percent(0.42));
        Assert.Equal("Invoice (Rechnung)", Display.Class("invoice"));
        Assert.Equal("unknown reason", Reasons.Exclusion("unknown reason"));

        // The German tax draft keeps German numbers in every interface language.
        Assert.Equal("1.234,56", Display.GermanEur(123_456));
    }

    [Fact]
    public void Every_purpose_check_and_review_reason_has_a_translated_name()
    {
        // Every purpose of the schema has its own text (Purpose + the enum name) in every
        // language, so that ExcludedNoPosition never shows an internal key.
        var purposes = Enum.GetNames<MusicianTax.Schema.Purpose>();
        foreach (var code in UiLanguages.Codes())
        {
            using (Lang.Use(UiLanguages.Get(code)!))
            {
                var t = Localizer.Current.T;
                foreach (var name in purposes)
                {
                    var key = JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
                    var property = typeof(Texts).GetProperty("Purpose" + name);
                    Assert.True(property is not null, $"no text Purpose{name}");
                    var text = (string)property.GetValue(t)!;
                    Assert.False(
                        string.IsNullOrWhiteSpace(text),
                        $"{code}: Purpose{name} is empty"
                    );
                    Assert.Equal(text, Display.Purpose(key));
                }
            }
        }

        // The checks and review reasons the pipeline writes (ConstraintChecker, Checks,
        // DocumentClassifier, Decoder, DocumentExtractor, TaxDraftBuilder) are translated:
        // in German no text may still read like an internal key.
        string[] checks =
        [
            "currency",
            "net_vat_gross",
            "lines_sum",
            "line_product",
            "vat_rate",
            "vat_statement",
            "vat_groups_sum",
            "group_rate",
            "group_sum",
            "statement_balance",
            "period_order",
        ];
        string[] reasons =
        [
            "no_profile",
            "out_of_scope",
            "low_margin:class",
            "low_margin:subtype",
            "low_margin:purpose",
            "einvoice_discrepancies",
            "rate_from_row:vat_breakdown",
            "amount_from_balance:statement_lines",
        ];
        string[] vatStatements =
        [
            "reverse_charge",
            "small_business_no_vat",
            "exempt_teaching",
            "exempt_cultural",
            "exempt_rent",
            "insurance_tax",
        ];
        using (Lang.Use(UiLanguages.German))
        {
            foreach (var name in checks)
            {
                Assert.NotEqual(name.Replace('_', ' '), Reasons.Check(name));
            }

            foreach (var reason in reasons)
            {
                var text = Reasons.Of(reason);
                Assert.DoesNotContain("_", text, StringComparison.Ordinal);
                Assert.NotEqual(reason.Replace('_', ' '), text);
            }

            foreach (var vat in vatStatements)
            {
                Assert.NotEqual(vat.Replace('_', ' '), Display.VatTreatment(vat));
            }

            foreach (var name in purposes)
            {
                var key = JsonNamingPolicy.SnakeCaseLower.ConvertName(name);
                Assert.NotEqual(key.Replace('_', ' '), Display.Purpose(key));
            }
        }
    }

    [Fact]
    public void Right_to_left_languages_are_marked_and_isolate_their_values()
    {
        foreach (var code in UiLanguages.Codes())
        {
            var format = Catalogue(code).Format;
            Assert.True(
                format.Direction is "ltr" or "rtl",
                $"{code}: direction is {format.Direction}"
            );
            Assert.Equal(code == "ar", format.IsRightToLeft);
        }

        // Left to right: nothing is added.
        Assert.Equal("Archive x opened.", Localizer.Format("Archive {0} opened.", "x"));
        Assert.Equal("€1,234.56", Display.Money(1234.56m, "EUR"));

        // Right to left: amounts, dates and percentages are left-to-right isolates (the
        // minus sign stays in front), inserted values first-strong isolates, and the German
        // amounts of the tax draft and the review fields stay plain.
        using (Lang.Use(UiLanguages.Get("ar")!))
        {
            Assert.Equal("\u2066-1,234.56 €\u2069", Display.Money(-1234.56m, "EUR"));
            Assert.Equal("\u206612.00 USD\u2069", Display.Money(12m, "USD"));
            Assert.Equal("\u206628/03/2026\u2069", Display.Date(new DateOnly(2026, 3, 28)));
            Assert.Equal("\u206642%\u2069", Display.Percent(0.42));
            Assert.Equal("\u20660.9\u2069", Display.Decimal1(0.9));
            Assert.Equal(
                "\u206628/12/2026 09:05:00 UTC\u2069",
                Display.Timestamp("2026-12-28T09:05:00Z")
            );
            Assert.Equal("1.234,56", Display.GermanEur(123_456));
            Assert.Equal(
                "تم فتح الأرشيف \u2068/home/a/Archiv\u2069.",
                Localizer.Format(Localizer.Current.T.ArchiveOpened, "/home/a/Archiv")
            );
            Assert.Equal("فاتورة (Rechnung)", Display.Class("invoice"));
            Assert.Equal(
                "لا يوجد سطر في EÜR لهذا الغرض: \u2068تكاليف التنقل (Fahrtkosten)\u2069",
                Reasons.Exclusion("no position for travel")
            );
            Assert.Equal(
                "غير مؤكد: \u2068المبلغ الإجمالي\u2069",
                Reasons.Of("low_margin:gross_total")
            );
        }

        Assert.Equal(UiLanguages.Get("ar"), SystemLanguage.Detect(_ => null, 0x0C01)); // ar-EG
        Assert.Equal(
            UiLanguages.Get("ar"),
            SystemLanguage.Detect(name => name == "LANG" ? "ar_EG.UTF-8" : null, null)
        );
    }

    [Fact]
    public void The_system_language_is_read_from_Windows_or_the_locale_variables()
    {
        static Func<string, string?> Env(params (string Name, string Value)[] vars) =>
            name => vars.FirstOrDefault(v => v.Name == name).Value;

        Assert.Equal(
            UiLanguages.English,
            SystemLanguage.Detect(Env(("LANG", "en_GB.UTF-8")), null)
        );
        Assert.Equal(UiLanguages.German, SystemLanguage.Detect(Env(("LANG", "de_AT.UTF-8")), null));
        Assert.Equal(
            UiLanguages.English,
            SystemLanguage.Detect(Env(("LANGUAGE", "en_US:de"), ("LANG", "de_DE.UTF-8")), null)
        );
        Assert.Equal(UiLanguages.German, SystemLanguage.Detect(Env(("LANG", "C.UTF-8")), null));
        Assert.Equal(UiLanguages.German, SystemLanguage.Detect(Env(("LANG", "xx_XX.UTF-8")), null));
        Assert.Equal(UiLanguages.German, SystemLanguage.Detect(Env(), null));
        Assert.Equal(UiLanguages.English, SystemLanguage.Detect(Env(), 0x0809)); // en-GB
        Assert.Equal(UiLanguages.German, SystemLanguage.Detect(Env(("LANG", "en_US")), 0x0407));
        Assert.Null(UiLanguages.Parse("dense"));
    }

    [Fact]
    public void The_settings_file_holds_only_the_language_and_is_written_atomically()
    {
        using var tmp = new TempDir();
        var store = new SettingsStore(Path.Combine(tmp.Path, "app", "settings.json"));
        Assert.Null(store.LoadLanguage());

        store.SaveLanguage(UiLanguages.German);
        Assert.Equal(UiLanguages.German, store.LoadLanguage());
        Assert.Equal(
            ["settings.json"],
            Directory.GetFiles(Path.GetDirectoryName(store.Path)!).Select(Path.GetFileName)
        );
        Assert.Contains(
            "\"language\": \"de\"",
            File.ReadAllText(store.Path),
            StringComparison.Ordinal
        );

        store.SaveLanguage(UiLanguages.English);
        Assert.Equal(UiLanguages.English, new SettingsStore(store.Path).LoadLanguage());

        File.WriteAllText(store.Path, "{ not json");
        Assert.Null(store.LoadLanguage());
        Assert.EndsWith(
            Path.Combine(SettingsStore.FolderName, SettingsStore.FileName),
            SettingsStore.DefaultPath(),
            StringComparison.Ordinal
        );
    }

    [Fact]
    public async Task The_first_start_asks_for_the_language_and_later_starts_do_not()
    {
        using var english = Lang.Use(UiLanguages.English);
        using var tmp = new TempDir();
        var store = new SettingsStore(Path.Combine(tmp.Path, "settings.json"));
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        await session.Dispatch(
            () =>
            {
                // First start: the chooser covers the window, preselected from the system.
                using (
                    var first = new MainWindowViewModel(
                        Repo.Options,
                        Repo.Models,
                        new FakeDialogs(),
                        store
                    )
                )
                {
                    var window = new MainWindow
                    {
                        DataContext = first,
                        Width = 1200,
                        Height = 800,
                    };
                    window.Show();
                    Ui.Settle();
                    Assert.True(first.IsChoosingLanguage);
                    Assert.False(first.IsUsable);
                    Assert.Equal(SystemLanguage.Detect(), first.SelectedLanguage);
                    Assert.True(
                        window.FindControl<Border>("LanguageChooser")!.IsEffectivelyVisible
                    );
                    Assert.False(window.FindControl<Button>("OpenButton")!.IsEffectivelyEnabled);

                    // Choosing previews the language; only confirming saves it.
                    first.SelectedLanguage = UiLanguages.German;
                    Ui.Settle();
                    Assert.Equal("Sprache wählen", Localizer.Current.T.ChooserTitle);
                    Assert.Null(store.LoadLanguage());
                    first.SelectedLanguage = UiLanguages.English;
                    first.ConfirmLanguageCommand.Execute(null);
                    Ui.Settle();
                    Assert.False(first.IsChoosingLanguage);
                    Assert.False(
                        window.FindControl<Border>("LanguageChooser")!.IsEffectivelyVisible
                    );
                    Assert.True(window.FindControl<Button>("OpenButton")!.IsEffectivelyEnabled);
                    Assert.Equal(UiLanguages.English, store.LoadLanguage());
                    window.Close();
                }

                // Later starts: the saved language, no chooser; the toolbar choice is saved at once.
                Localizer.Current.Language = UiLanguages.German;
                using (
                    var later = new MainWindowViewModel(
                        Repo.Options,
                        Repo.Models,
                        new FakeDialogs(),
                        store
                    )
                )
                {
                    Assert.False(later.IsChoosingLanguage);
                    Assert.Equal(UiLanguages.English, Localizer.Current.Language);
                    later.SelectedLanguage = UiLanguages.German;
                    Assert.Equal(UiLanguages.German, store.LoadLanguage());
                }

                // Without a settings store (tests, screenshots) nothing is asked or saved.
                using (
                    var none = new MainWindowViewModel(Repo.Options, Repo.Models, new FakeDialogs())
                )
                {
                    Assert.False(none.IsChoosingLanguage);
                    none.SelectedLanguage = UiLanguages.English;
                    Assert.Equal(UiLanguages.German, store.LoadLanguage());
                }

                return Task.CompletedTask;
            },
            CancellationToken.None
        );
    }

    [Fact]
    public async Task Switching_the_language_updates_the_whole_window_at_once()
    {
        using var english = Lang.Use(UiLanguages.English);
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        await session.Dispatch(
            () =>
            {
                using var main = new MainWindowViewModel(
                    Repo.Options,
                    Repo.Models,
                    new FakeDialogs()
                );
                var window = new MainWindow
                {
                    DataContext = main,
                    Width = 1400,
                    Height = 800,
                };
                window.Show();
                Ui.Settle();
                Assert.True(Shows(window, "Your documents, your computer"));
                Assert.Equal(
                    "Open or create archive…",
                    window.FindControl<Button>("OpenButton")!.Content
                );

                // The views hold their texts weakly: they must survive a collection.
                GC.Collect();
                GC.WaitForPendingFinalizers();

                // The toolbar's combo box switches the language.
                var box = window.FindControl<ComboBox>("LanguageBox")!;
                Assert.True(box.IsEffectivelyVisible);
                Assert.True(
                    window.FindControl<Avalonia.Controls.Shapes.Path>("Globe")!.IsEffectivelyVisible
                );
                box.SelectedItem = main.Languages.Single(l => l == UiLanguages.German);
                Ui.Settle();
                Assert.Equal(UiLanguages.German, Localizer.Current.Language);
                Assert.True(Shows(window, "Ihre Belege, Ihr Computer"));
                Assert.False(Shows(window, "Your documents, your computer"));
                Assert.Equal(
                    "Archiv öffnen oder anlegen…",
                    window.FindControl<Button>("OpenButton")!.Content
                );
                Assert.Equal(UiLanguages.German.Texts.Ready, main.Status);
                Assert.Equal("Kein Archiv geöffnet", main.ArchiveName);
                Assert.Equal(MainWindowViewModel.ProductName, window.Title);

                Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, window.FlowDirection);

                // Arabic mirrors the window at once; the German values stay left to right.
                box.SelectedItem = main.Languages.Single(l => l.Code == "ar");
                Ui.Settle();
                Assert.True(Shows(window, UiLanguages.Get("ar")!.Texts.WelcomeTitle));
                Assert.Equal(Avalonia.Media.FlowDirection.RightToLeft, window.FlowDirection);
                Assert.Equal(
                    Avalonia.Media.FlowDirection.RightToLeft,
                    window.FindControl<Button>("OpenButton")!.FlowDirection
                );

                main.SelectedLanguage = UiLanguages.English;
                Ui.Settle();
                Assert.True(Shows(window, "Your documents, your computer"));
                Assert.Same(main.Languages[1], box.SelectedItem);
                Assert.Equal(Avalonia.Media.FlowDirection.LeftToRight, window.FlowDirection);
                window.Close();
                return Task.CompletedTask;
            },
            CancellationToken.None
        );
    }

    [Fact]
    public async Task Switching_the_language_with_an_open_archive_keeps_the_edits()
    {
        using var english = Lang.Use(UiLanguages.English);
        using var tmp = new TempDir();
        using var session = HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder));
        await session.Dispatch(
            async () =>
            {
                var dialogs = new FakeDialogs { Folder = Path.Combine(tmp.Path, "Archiv") };
                Repo.WriteProfile(dialogs.Folder);
                using var main = new MainWindowViewModel(Repo.Options, Repo.Models, dialogs);
                var window = new MainWindow { DataContext = main };
                window.Show();
                await main.OpenArchiveCommand.ExecuteAsync(null);
                await main.ImportFilesAsync([
                    Repo.Pdf("doc_dv318kjvyaqbr357cez1"),
                    Repo.Pdf("doc_s7rxstcn690w939f3jaq"),
                ]);
                Assert.StartsWith("2 added", main.Status, StringComparison.Ordinal);
                main.Review.Selected = main.Review.Queue.Single(q =>
                    main.Documents.Single(d => d.Id == q.Id).OriginalName
                    == "doc_dv318kjvyaqbr357cez1.pdf"
                );
                await main.Review.Loaded;
                var field = main.Review.Fields.First(f => f.Key == "document_number");
                Assert.Equal("Document number", field.Label);
                field.Text = "EDITED-1";

                main.SelectedLanguage = UiLanguages.German;
                Ui.Settle();
                Assert.StartsWith("2 hinzugefügt", main.Status, StringComparison.Ordinal);
                Assert.Equal("Zu prüfen: 2 von 2", main.Review.QueueTitle);
                Assert.Equal("2 Belege · 2 zu prüfen", main.CountsText);
                Assert.Same(field, main.Review.Fields.First(f => f.Key == "document_number"));
                Assert.Equal("Belegnummer", field.Label);
                Assert.Equal("EDITED-1", field.Text);
                Assert.StartsWith("Risiko", main.Review.RiskText, StringComparison.Ordinal);
                Assert.All(main.Review.Queue, q =>
                    Assert.StartsWith("Risiko", q.RiskText, StringComparison.Ordinal)
                );
                Assert.Contains("Kontoauszug", main.Payments.Summary, StringComparison.Ordinal);
                Assert.Contains("gezählt", main.TaxDraft.CountsText, StringComparison.Ordinal);
                Assert.Contains(main.TaxDraft.Warnings, w =>
                    w.StartsWith("Die Steuerzuordnung", StringComparison.Ordinal)
                );
                Assert.Contains(
                    "nicht zur Abgabe",
                    main.TaxDraft.Heading,
                    StringComparison.Ordinal
                );
                Assert.Contains(main.Audit.Entries, e => e.Action == "aufgenommen");
                Assert.Equal(
                    "Kontoauszug",
                    main.Review.ClassOptions.Single(o => o.Key == "bank_statement").Label
                );

                // The tax draft's warning not to file it shows in both languages.
                main.SelectedTab = 2;
                Ui.Settle();
                Assert.True(Shows(window, UiLanguages.German.Texts.DraftNotForFiling));
                main.SelectedLanguage = UiLanguages.English;
                Ui.Settle();
                Assert.True(Shows(window, UiLanguages.English.Texts.DraftNotForFiling));
                Assert.Contains(
                    "nicht zur Abgabe",
                    main.TaxDraft.Heading,
                    StringComparison.Ordinal
                );
                Assert.Equal("EDITED-1", field.Text);
                window.Close();
            },
            CancellationToken.None
        );
    }

    private static bool Shows(Window window, string text) =>
        window
            .GetVisualDescendants()
            .OfType<TextBlock>()
            .Any(t => t.IsEffectivelyVisible && t.Text == text);
}

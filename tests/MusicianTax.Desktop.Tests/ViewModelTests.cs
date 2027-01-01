using System.Text.Json.Nodes;
using MusicianTax.Archive;
using MusicianTax.Desktop.Localization;
using MusicianTax.Desktop.Services;
using MusicianTax.Desktop.ViewModels;
using MusicianTax.Schema;

namespace MusicianTax.Desktop.Tests;

/// <summary>View models and helpers without a window.</summary>
public sealed class ViewModelTests
{
    private static JsonNode Present(string visible) =>
        JsonNode.Parse(
            $$"""{"state":"present","value":{"minor":10500,"currency":"EUR"},"visible_text":"{{visible}}","evidence":[{"page":1,"box":{"x0":0.1,"y0":0.2,"x1":0.3,"y1":0.25},"token_ids":["t1"]}]}"""
        )!;

    [Fact]
    public void A_field_reports_its_correction()
    {
        var f = new FieldViewModel("gross_total", Present("105,00 €"), 0.42, true, 0.9);
        Assert.Equal("105,00 €", f.Text);
        Assert.True(f.NeedsAttention);
        Assert.Equal("confidence 42%", f.Hint);
        Assert.Single(f.Evidence);
        Assert.Null(f.Change);

        f.Text = " 105,00 € ";
        Assert.False(f.IsChanged);
        f.Text = "150,00 €";
        Assert.Equal(("gross_total", "150,00 €"), f.Change);
        f.Text = "";
        Assert.Equal(("gross_total", FieldStates.Absent), f.Change);
        f.Revert();
        Assert.Null(f.Change);
    }

    [Fact]
    public void Ambiguous_and_absent_fields_have_no_text()
    {
        var ambiguous = new FieldViewModel(
            "document_date",
            JsonNode.Parse(
                """{"state":"ambiguous","candidates":[{"value":"2026-01-02","visible_text":"02.01.2026","evidence":[]},{"value":"2026-01-03","visible_text":"03.01.2026","evidence":[]}]}"""
            ),
            null,
            true,
            0.9
        );
        Assert.Equal("", ambiguous.Text);
        Assert.True(ambiguous.NeedsAttention);
        Assert.Equal("ambiguous: 02.01.2026 / 03.01.2026", ambiguous.Hint);

        var absent = new FieldViewModel("due_date", null, null, true, 0.9);
        Assert.Equal(FieldStates.Absent, absent.State);
        Assert.False(absent.NeedsAttention);
        absent.Text = "15.02.2026";
        Assert.Equal(("due_date", "15.02.2026"), absent.Change);
    }

    [Fact]
    public void Values_are_shown_in_German_formats()
    {
        using var german = Lang.Use(UiLanguages.German);
        Assert.Equal("1.234,50", Display.Amount(1234.5m));
        Assert.Equal("-0,07", Display.Amount(-0.07m));
        Assert.Equal("12.345,67", Display.Eur(1_234_567));
        Assert.Equal("05.03.2026", Display.Date(new DateOnly(2026, 3, 5)));
        Assert.Equal("Bruttobetrag", Display.Field("gross_total"));
        Assert.Equal(
            "Prüfung fehlgeschlagen: Netto + USt ≠ Brutto",
            Reasons.Of("check:net_vat_gross")
        );
        Assert.Equal("Bruttobetrag: niedrige Bewertung", Reasons.Of("low_score:gross_total"));
    }

    [Fact]
    public void Options_find_the_models_and_the_mapping_of_the_repository()
    {
        var o = DesktopOptions.Parse(["--no-ocr", "some/archive"], Repo.Root);
        Assert.NotNull(o.Models);
        Assert.True(o.Models!.NoOcr);
        Assert.Equal(Path.Combine(Repo.Root, "models"), o.Models.ModelsDir);
        Assert.NotNull(o.MappingFile);
        Assert.Equal("some/archive", o.Archive);

        var none = DesktopOptions.Parse([], Path.GetTempPath());
        Assert.Null(none.MappingFile);
    }

    [Fact]
    public void Options_find_the_models_in_the_resources_of_a_macos_bundle()
    {
        // The layout of dev/publish.py: executables in Contents/MacOS, data in Contents/Resources.
        var root = Path.Combine(Path.GetTempPath(), $"mtax-bundle-{Guid.NewGuid():N}");
        try
        {
            var macos = Path.Combine(root, "Musician Tax Assistant.app", "Contents", "MacOS");
            var resources = Path.Combine(Path.GetDirectoryName(macos)!, "Resources");
            var models = Path.Combine(resources, "models");
            Directory.CreateDirectory(macos);
            Directory.CreateDirectory(Path.Combine(models, "doc-classifier"));
            File.WriteAllText(Path.Combine(models, "doc-classifier", "model.json"), "{}");
            // Other models around the bundle (e.g. a checkout) must not win over its own.
            var outer = Path.Combine(root, "models", "doc-classifier");
            Directory.CreateDirectory(outer);
            File.WriteAllText(Path.Combine(outer, "model.json"), "{}");
            var mapping = ModelPaths.MappingNextTo(models);
            Directory.CreateDirectory(Path.GetDirectoryName(mapping)!);
            File.WriteAllText(mapping, "{}");

            var o = DesktopOptions.Parse(
                [],
                macos,
                Path.GetFullPath(Path.Combine(macos, "..", "Resources"))
            );
            Assert.Equal(models, o.Models?.ModelsDir);
            Assert.Equal(Path.Combine(resources, "mappings", "de", "euer-2026.json"), mapping);
            Assert.Equal(Path.GetFullPath(mapping), Path.GetFullPath(o.MappingFile!));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }

        var dirs = ModelPaths.ApplicationSearchDirs("cwd");
        Assert.Equal(AppContext.BaseDirectory, dirs[0]);
        Assert.Equal(
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources")),
            dirs[1]
        );
        Assert.Equal("cwd", dirs[^1]);
    }

    [Fact]
    public void The_queue_item_shows_its_risk_level()
    {
        Assert.Equal("high", Level(0.7, false));
        Assert.Equal("medium", Level(0.2, false));
        Assert.Equal("low", Level(0.01, false));
        Assert.Equal("reviewed", Level(0.7, true));
    }

    private static string Level(double risk, bool reviewed) =>
        new QueueItemViewModel(
            new Archive.DocumentRow
            {
                Sha256 = "0",
                OriginalName = "a.pdf",
                StoredPath = "originals/0.pdf",
                AddedAt = "2026-12-28T00:00:00Z",
                Class = "invoice",
                Direction = "expense",
                Risk = risk,
                Reviewed = reviewed,
                ClassifierVersion = "c",
                ExtractorVersion = "e",
                IngestedJson = "{}",
                ClassificationJson = "{}",
                ExtractionJson = "{}",
                ConstraintsJson = "{}",
                FieldsJson = EmptyFields,
                Fingerprint = "",
            }
        ).Level;

    /// <summary>A workspace without an archive, for view models that only show what they are given.</summary>
    private sealed class NoArchive : IWorkspace
    {
        public ArchiveSession? Session => null;

        public Task<bool> RunAsync(string busyText, Func<ArchiveSession, Task> work) =>
            Task.FromResult(false);

        public Task ReloadAsync(long? select = null) => Task.CompletedTask;

        public void Report(Func<string> message) { }

        public IReadOnlyList<DocumentRow> Documents => [];

        public IDialogService Dialogs { get; } = new FakeDialogs();
    }

    [Fact]
    public void The_VAT_table_and_the_mapping_status_show_no_internal_words()
    {
        var mapping = Json.Read<TaxMapping>(
            Path.Combine(Repo.Root, "mappings", "de", "euer-2026.json")
        );
        var draft = new TaxDraft
        {
            MappingId = mapping.Id,
            MappingVersion = mapping.Version,
            MappingStatus = "unreviewed",
            TaxYear = 2026,
            Lines = [],
            Vat =
            [
                new VatLine("output", "19%", 100_00, 19_00),
                new VatLine("input", "mixed", 50_00, 6_00),
                new VatLine("input", "unknown", 20_00, 0),
            ],
            Excluded = [],
            DatedByDocument = [],
            Warnings = [],
        };
        var vm = new TaxDraftViewModel(new NoArchive(), mapping);
        vm.Show(draft, include: false, reconcile: false);
        Assert.Equal(["19%", "mixed", "unknown"], vm.Vat.Select(v => v.Rate));
        Assert.Contains("status unreviewed.", vm.MappingText, StringComparison.Ordinal);

        // Every language has its own words, and a change of language shows them at once.
        foreach (var code in UiLanguages.Codes())
        {
            using (Lang.Use(UiLanguages.Get(code)!))
            {
                vm.Relocalize();
                var t = Localizer.Current.T;
                Assert.Equal(
                    ["Umsatzsteuer", "Vorsteuer", "Vorsteuer"],
                    vm.Vat.Select(v => v.Side)
                );
                Assert.Equal(
                    ["19%", t.DraftRateMixed, t.DraftRateUnknown],
                    vm.Vat.Select(v => v.Rate)
                );
                Assert.Contains(t.DraftMappingUnreviewed, vm.MappingText, StringComparison.Ordinal);
                if (code != "en")
                {
                    Assert.DoesNotContain(vm.Vat, v => v.Rate is "mixed" or "unknown");
                    Assert.DoesNotContain("unreviewed", vm.MappingText, StringComparison.Ordinal);
                }
            }
        }

        using (Lang.Use(UiLanguages.German))
        {
            vm.Relocalize();
            Assert.Equal(["19%", "gemischt", "unbekannt"], vm.Vat.Select(v => v.Rate));
            Assert.Contains("Status ungeprüft.", vm.MappingText, StringComparison.Ordinal);
        }

        Assert.Equal(
            "geprüft",
            Localize(UiLanguages.German, () => Display.MappingStatus("reviewed"))
        );
    }

    private static string Localize(UiLanguage language, Func<string> text)
    {
        using (Lang.Use(language))
        {
            return text();
        }
    }

    private static readonly string EmptyFields = BuildEmptyFields();

    private static string BuildEmptyFields()
    {
        var o = new JsonObject();
        foreach (
            var key in new[]
            {
                "document_number",
                "document_date",
                "service_period_start",
                "service_period_end",
                "due_date",
                "issuer_name",
                "issuer_vat_id",
                "issuer_tax_number",
                "issuer_iban",
                "recipient_name",
                "currency",
                "net_total",
                "vat_total",
                "gross_total",
                "printed_vat_treatment",
                "payment_reference",
                "account_iban",
                "opening_balance",
                "closing_balance",
            }
        )
        {
            o[key] = new JsonObject { ["state"] = "absent" };
        }

        o["line_items"] = new JsonArray();
        o["vat_breakdown"] = new JsonArray();
        o["statement_lines"] = new JsonArray();
        return o.ToJsonString();
    }
}

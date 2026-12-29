using MusicianTax.Archive;
using MusicianTax.Classification;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Ingestion;
using MusicianTax.Schema;

namespace MusicianTax.IntegrationTests;

/// <summary>The application core (DESIGN.md §7.10) on fixture documents with the shipped models.</summary>
public sealed class ArchiveTests : IDisposable
{
    private static readonly string Root = IngestionTests.FindRoot();
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(),
        "mtax-archive-it-" + Guid.NewGuid().ToString("N")
    );

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Add_correct_export_backup_restore()
    {
        var fixture = Path.Combine(Root, "tests", "fixtures", "synthetic");
        var data = DatasetLabels.Load(fixture);
        var files = data
            .Documents.Where(d =>
                d.Kind == DocumentKind.Native && data.Labels[d.Id].Class == "invoice"
            )
            .Take(3)
            .Select(d => Path.Combine(fixture, d.File))
            .ToList();
        Assert.Equal(3, files.Count);
        using var classifier = ClassifierModel.Load(
            Path.Combine(Root, "models", "doc-classifier"),
            useFusion: true
        );
        using var extractor = ExtractorModel.Load(Path.Combine(Root, "models", "field-extractor"));
        long first;
        using (var store = ArchiveStore.Open(Path.Combine(_dir, "archive")))
        {
            var service = new ArchiveService(
                store,
                classifier,
                extractor,
                null,
                new IngestionOptions(),
                null
            );
            var added = files
                .Select(f => service.Add(File.ReadAllBytes(f), Path.GetFileName(f)))
                .ToList();
            Assert.All(added, a => Assert.False(a.Duplicate));
            Assert.All(added, a => Assert.True(File.Exists(store.FullPath(a.Document.NamedPath!))));
            Assert.True(service.Add(File.ReadAllBytes(files[0]), "again.pdf").Duplicate);

            // Confirming a document teaches a template; the audit log records it.
            first = added[0].Document.Id;
            var reviewed = service.Confirm(first);
            Assert.True(reviewed.Reviewed);
            Assert.Single(store.Templates());
            Assert.Contains(store.AuditLog(first), e => e.Action == "corrected");

            // The user's class decision: fields are extracted again, the change is audited,
            // and the document stays unreviewed.
            var other = added[1].Document.Id;
            var receipt = service.SetClass(other, "receipt");
            Assert.Equal("receipt", receipt.Class);
            Assert.Equal("expense", receipt.Direction);
            Assert.False(receipt.Reviewed);
            Assert.Contains(store.AuditLog(other), e => e.Action == "class_changed");
            Assert.Equal("unknown", service.SetClass(other, "unknown").Class);
            Assert.Throws<ArgumentException>(() => service.SetClass(other, "flyer"));

            var csv = Path.Combine(_dir, "export.csv");
            service.Export(csv);
            Assert.Equal(4, File.ReadAllLines(csv).Length);
            store.Backup(Path.Combine(_dir, "backup.zip"));
        }

        using var restored = ArchiveStore.Restore(
            Path.Combine(_dir, "backup.zip"),
            Path.Combine(_dir, "restored")
        );
        Assert.Equal(3, restored.Store.Documents().Count);
        Assert.True(restored.Store.Document(first)!.Reviewed);
    }

    [Fact]
    public void A_saved_profile_decides_unreviewed_invoices_again()
    {
        var fixture = Path.Combine(Root, "tests", "fixtures", "synthetic");
        string Pdf(string id) => Path.Combine(fixture, "pdf", id + ".pdf");
        using var classifier = ClassifierModel.Load(
            Path.Combine(Root, "models", "doc-classifier"),
            useFusion: true
        );
        using var extractor = ExtractorModel.Load(Path.Combine(Root, "models", "field-extractor"));
        using var store = ArchiveStore.Open(Path.Combine(_dir, "profile"));
        var service = new ArchiveService(
            store,
            classifier,
            extractor,
            null,
            new IngestionOptions(),
            ProfileEditing.Read(store.Root)
        );
        Assert.Null(service.Profile);
        // Imported without a profile: an outgoing and an incoming invoice, and a third
        // invoice that is confirmed before the profile is saved.
        var outgoing = service
            .Add(File.ReadAllBytes(Pdf("doc_dv318kjvyaqbr357cez1")), "out.pdf")
            .Document;
        var incoming = service
            .Add(File.ReadAllBytes(Pdf("doc_g4wzn9ggsbr7y0zbwre5")), "in.pdf")
            .Document;
        Assert.Equal(DocumentClassifier.Unknown, outgoing.Direction);
        Assert.Contains("no_profile", outgoing.ClassificationJson, StringComparison.Ordinal);
        var reviewed = service.Confirm(
            service
                .Add(File.ReadAllBytes(Pdf("doc_6d8xtcjje72vqf75gtxx")), "credit.pdf")
                .Document.Id
        );

        // A profile with an error is refused and changes nothing.
        Assert.Throws<ArgumentException>(() =>
            service.SaveProfile(new UserProfile { Names = ["Felix"], Ibans = ["DE00 1234"] })
        );
        Assert.False(File.Exists(Path.Combine(store.Root, ArchiveStore.ProfileFile)));
        Assert.Null(service.Profile);

        var musician = DatasetLabels.Load(fixture).ProfilesByWorld["wld_dt4wnmjy6dch6x2jbh85"];
        var result = service.SaveProfile(musician with { Names = [.. musician.Names, ""] });
        Assert.Equal(musician.Names, result.Profile.Names);
        Assert.Equal(musician.Names, ProfileEditing.Read(store.Root)!.Names);
        Assert.Same(result.Profile, service.Profile);
        // One audit entry without a document, on one line, with the profile before and after.
        var saved = Assert.Single(store.AuditLog(), e => e.Action == "profile_saved");
        Assert.Null(saved.DocumentId);
        Assert.StartsWith(
            "{\"before\":null,\"after\":{",
            saved.DetailJson,
            StringComparison.Ordinal
        );
        Assert.DoesNotContain('\n', saved.DetailJson);

        // The unreviewed invoices are decided again; the reviewed document is not touched.
        Assert.Contains(outgoing.Id, result.Redecided);
        Assert.DoesNotContain(reviewed.Id, result.Redecided);
        var now = store.Document(outgoing.Id)!;
        Assert.Equal("income", now.Direction);
        Assert.DoesNotContain("no_profile", now.ClassificationJson, StringComparison.Ordinal);
        Assert.Equal(outgoing.FieldsJson, now.FieldsJson);
        Assert.Contains("Einnahme", now.NamedPath, StringComparison.Ordinal);
        Assert.True(File.Exists(store.FullPath(now.NamedPath!)));
        Assert.Contains(store.AuditLog(outgoing.Id), e => e.Action == "profile_applied");
        Assert.Equal("expense", store.Document(incoming.Id)!.Direction);
        Assert.Equal(reviewed.ClassificationJson, store.Document(reviewed.Id)!.ClassificationJson);

        // Saving the same profile again changes no document.
        Assert.Empty(service.SaveProfile(result.Profile).Redecided);
    }

    [Fact]
    public void Line_items_are_corrected_audited_and_counted_in_the_draft()
    {
        var fixture = Path.Combine(Root, "tests", "fixtures", "synthetic");
        // A till receipt with three line items.
        var file = Path.Combine(fixture, "pdf", "doc_fh73pwa00j8qsa82t01b.pdf");
        using var classifier = ClassifierModel.Load(
            Path.Combine(Root, "models", "doc-classifier"),
            useFusion: true
        );
        using var extractor = ExtractorModel.Load(Path.Combine(Root, "models", "field-extractor"));
        using var store = ArchiveStore.Open(Path.Combine(_dir, "lines"));
        var service = new ArchiveService(
            store,
            classifier,
            extractor,
            null,
            new IngestionOptions(),
            null
        );
        var row = service.Add(File.ReadAllBytes(file), Path.GetFileName(file)).Document;
        Assert.True(row.Fields.LineItems.Count >= 2);
        var extraction = row.ExtractionJson;
        var lines = row.Fields.LineItems;
        Assert.Null(row.LinePurposes);

        // A line that cannot be saved changes nothing.
        Assert.Throws<ArgumentException>(() =>
            service.Correct(row.Id, [], [new LineItemInput { Source = 0, LineTotal = "viel" }])
        );
        Assert.False(store.Document(row.Id)!.Reviewed);

        // Edit the first line, delete the second, add one.
        var corrected = service.Correct(
            row.Id,
            [],
            [
                new LineItemInput
                {
                    Source = 0,
                    Description = "Saiten (korrigiert)",
                    Purpose = "accessories",
                },
                .. Enumerable
                    .Range(2, lines.Count - 2)
                    .Select(i => new LineItemInput { Source = i }),
                new LineItemInput
                {
                    Description = "Porto",
                    LineTotal = "4,90",
                    VatRate = "19 %",
                },
            ]
        );

        Assert.True(corrected.Reviewed);
        Assert.Equal(extraction, corrected.ExtractionJson);
        var now = corrected.Fields.LineItems;
        Assert.Equal(lines.Count, now.Count);
        Assert.Equal("Saiten (korrigiert)", ((FieldValue<string>.Present)now[0].Description).Value);
        // An untouched value keeps what was read, with its evidence.
        Assert.Equal(
            System.Text.Json.JsonSerializer.Serialize(lines[0].LineTotal, Json.Compact),
            System.Text.Json.JsonSerializer.Serialize(now[0].LineTotal, Json.Compact)
        );
        Assert.Equal(490, ((FieldValue<Money>.Present)now[^1].LineTotal).Value.Minor);
        Assert.Equal("accessories", corrected.LinePurposes![0]);
        Assert.Equal(now.Count, corrected.LinePurposes.Count);

        var audit = System.Text.Json.Nodes.JsonNode.Parse(
            store.AuditLog(row.Id).Last(e => e.Action == "corrected").DetailJson
        )!;
        var ops = audit["lines"]!.AsArray().Select(c => (string)c!["op"]!).ToList();
        Assert.Equal(["edit", "add", "delete"], ops.Distinct());
        Assert.Contains("delete", ops);
        var edit = audit["lines"]!.AsArray().First(c => (string)c!["op"]! == "edit")!;
        Assert.Equal("Saiten (korrigiert)", (string)edit["after"]!["description"]!["value"]!);
        Assert.NotNull(edit["before"]!["description"]);

        // The tax draft gets the corrected lines; a new class reads the lines again.
        var item = Assert.Single(ArchivePayments.DraftItems([corrected], null, 2026));
        Assert.Equal(now.Count(l => l.LineTotal is FieldValue<Money>.Present), item.Lines!.Count);
        Assert.Null(service.SetClass(row.Id, "invoice").LinePurposes);
    }

    [Fact]
    public void A_business_share_is_saved_audited_and_counted_in_the_draft()
    {
        var fixture = Path.Combine(Root, "tests", "fixtures", "synthetic");
        // A till receipt: an expense.
        var file = Path.Combine(fixture, "pdf", "doc_fh73pwa00j8qsa82t01b.pdf");
        using var classifier = ClassifierModel.Load(
            Path.Combine(Root, "models", "doc-classifier"),
            useFusion: true
        );
        using var extractor = ExtractorModel.Load(Path.Combine(Root, "models", "field-extractor"));
        using var store = ArchiveStore.Open(Path.Combine(_dir, "share"));
        var service = new ArchiveService(
            store,
            classifier,
            extractor,
            null,
            new IngestionOptions(),
            null
        );
        var row = service.Add(File.ReadAllBytes(file), Path.GetFileName(file)).Document;
        Assert.Equal("expense", row.Direction);
        Assert.Null(row.BusinessShare);

        // A share that is no whole percentage changes nothing.
        Assert.Throws<ArgumentException>(() => service.Correct(row.Id, [], businessShare: "120"));
        Assert.False(store.Document(row.Id)!.Reviewed);

        var corrected = service.Correct(row.Id, [], businessShare: "60 %");
        Assert.True(corrected.Reviewed);
        Assert.Equal(60, corrected.BusinessShare);
        var audit = System.Text.Json.Nodes.JsonNode.Parse(
            store.AuditLog(row.Id).Last(e => e.Action == "corrected").DetailJson
        )!;
        Assert.Null(audit["business_share"]!["before"]);
        Assert.Equal(60, (int)audit["business_share"]!["after"]!);
        Assert.Equal(
            60,
            Assert.Single(ArchivePayments.DraftItems([corrected], null, 2026)).BusinessShare
        );

        // Kept when not given, cleared by an empty text.
        Assert.Equal(60, service.Correct(row.Id, []).BusinessShare);
        Assert.Null(service.Correct(row.Id, [], businessShare: "").BusinessShare);

        // Income has no business share.
        service.SetClass(row.Id, "royalty_statement");
        Assert.Throws<ArgumentException>(() => service.Correct(row.Id, [], businessShare: "50"));
    }
}

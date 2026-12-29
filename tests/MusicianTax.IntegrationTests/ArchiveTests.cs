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
}

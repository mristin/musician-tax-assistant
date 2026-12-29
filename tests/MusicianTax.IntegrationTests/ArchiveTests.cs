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
}

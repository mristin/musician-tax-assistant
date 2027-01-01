using MusicianTax.Archive;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public sealed class ArchiveTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(),
        "mtax-archive-" + Guid.NewGuid().ToString("N")
    );

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }

        foreach (var f in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(_dir) + "*.zip"))
        {
            File.Delete(f);
        }
    }

    [Theory]
    [InlineData("CON", ".pdf", "_CON.pdf")]
    [InlineData("a.", ".pdf", "a.pdf")]
    [InlineData("Ka\u0308se", ".pdf", "K\u00e4se.pdf")] // NFD (macOS) → NFC
    public void Names_are_valid_on_every_filesystem(string stem, string ext, string expected) =>
        Assert.Equal(expected, FileNaming.Sanitize(stem, ext));

    [Fact]
    public void Names_follow_the_pattern_and_avoid_collisions()
    {
        var f = Fixtures.EmptyFields() with
        {
            DocumentDate = new FieldValue<DateOnly>.Present(new DateOnly(2026, 12, 15), "", []),
            IssuerName = new FieldValue<string>.Present(
                "Notenhaus <Lindenberg>: Noten/Zubehör",
                "",
                []
            ),
            GrossTotal = new FieldValue<Money>.Present(new Money(27370, Currency.Eur), "", []),
            DocumentNumber = new FieldValue<string>.Present("RE 0042", "", []),
        };
        var name = FileNaming.For(f, "expense", "invoice", ".pdf");
        Assert.Equal(
            "2026-12-15_Ausgabe_Notenhaus-Lindenberg-Noten-Zubehör_273.70-EUR_RE-0042.pdf",
            name
        );
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            name,
            name.Replace(".pdf", "_2.pdf", StringComparison.Ordinal),
        };
        Assert.EndsWith("_3.pdf", FileNaming.Unique(name, taken.Contains));
        Assert.True(
            FileNaming.Sanitize(new string('x', 500), ".pdf").Length <= FileNaming.MaxLength
        );
    }

    [Fact]
    public void Exports_escape_formulas_but_keep_numbers()
    {
        var csv = Exporter.Csv(
            ["a", "b", "c"],
            [
                ["=HYPERLINK(\"x\")", -17.18m, "Müller, \"Noten\""],
            ]
        );
        Assert.Equal(
            "a,b,c\r\n\"'=HYPERLINK(\"\"x\"\")\",-17.18,\"Müller, \"\"Noten\"\"\"\r\n",
            csv
        );
        var xlsx = Exporter.Xlsx(
            ["a"],
            [
                ["@SUM(A1)"],
            ]
        );
        Assert.Equal(
            xlsx,
            Exporter.Xlsx(
                ["a"],
                [
                    ["@SUM(A1)"],
                ]
            )
        ); // deterministic
        using var zip = new System.IO.Compression.ZipArchive(new MemoryStream(xlsx));
        using var sheet = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        Assert.Contains("&apos;@SUM(A1)", sheet.ReadToEnd(), StringComparison.Ordinal);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
    }

    [Fact]
    public void The_store_migrates_audits_backs_up_and_restores()
    {
        var root = Path.Combine(_dir, "a");
        long id;
        using (var store = ArchiveStore.Open(root, new FixedClock()))
        {
            Assert.Equal(ArchiveStore.Migrations()[^1].Version, store.SchemaVersion);
            var bytes = "%PDF-1.4 test"u8.ToArray();
            var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
            File.WriteAllBytes(store.FullPath("originals/" + sha + ".pdf"), bytes);
            id = store.Insert(
                new DocumentRow
                {
                    Sha256 = sha,
                    OriginalName = "scan.pdf",
                    StoredPath = "originals/" + sha + ".pdf",
                    AddedAt = store.Now(),
                    Class = "invoice",
                    Direction = "expense",
                    Risk = 0.5,
                    Reviewed = false,
                    ClassifierVersion = "c",
                    ExtractorVersion = "e",
                    IngestedJson = "{}",
                    ClassificationJson = "{}",
                    ExtractionJson = "{}",
                    ConstraintsJson = "{}",
                    FieldsJson = System.Text.Encoding.UTF8.GetString(
                        Json.ToBytes(Fixtures.EmptyFields())
                    ),
                    Fingerprint = ":0000000000000000",
                },
                "{}"
            );
            Assert.Equal("2026-12-27T12:00:00.000Z", store.Document(id)!.AddedAt);
            Assert.Equal(
                ["migrated", "migrated", "migrated", "added"],
                store.AuditLog().Select(e => e.Action)
            );
            store.Backup(_dir + "-backup.zip");
        }

        using (
            var restored = ArchiveStore.Restore(
                _dir + "-backup.zip",
                Path.Combine(_dir, "b"),
                clock: new FixedClock()
            )
        )
        {
            Assert.Equal("scan.pdf", restored.Store.Document(id)!.OriginalName);
        }

        // A changed original fails verification.
        var c = Path.Combine(_dir, "c");
        using (
            var zip = System.IO.Compression.ZipFile.Open(
                _dir + "-backup.zip",
                System.IO.Compression.ZipArchiveMode.Update
            )
        )
        {
            var entry = zip.Entries.Single(e =>
                e.FullName.StartsWith("originals/", StringComparison.Ordinal)
            );
            var name = entry.FullName;
            entry.Delete();
            using var w = new StreamWriter(zip.CreateEntry(name).Open());
            w.Write("tampered");
        }

        var damaged = Assert.Throws<BackupException>(() =>
            ArchiveStore.Restore(_dir + "-backup.zip", c).Dispose()
        );
        Assert.Equal(BackupProblem.DamagedOriginal, damaged.Problem);
        Assert.Equal(id, damaged.DocumentId);
        Assert.False(Directory.Exists(c));
    }
}

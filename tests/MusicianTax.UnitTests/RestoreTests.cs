using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using MusicianTax.Archive;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

/// <summary>Restoring a backup: verified first, never over other files, never half done (S28).</summary>
public sealed class RestoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(
        Path.GetTempPath(),
        "mtax-restore-" + Guid.NewGuid().ToString("N")
    );

    public RestoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 29, 9, 30, 0, TimeSpan.Zero);

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    /// <summary>Gives the time once (the name of the safety copy), then fails: a failure after unpacking.</summary>
    private sealed class FailingClock : TimeProvider
    {
        private int _calls;

        public override DateTimeOffset GetUtcNow() =>
            ++_calls == 1
                ? new DateTimeOffset(2026, 12, 29, 9, 30, 0, TimeSpan.Zero)
                : throw new IOException("disk full");

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    /// <summary>An archive with <paramref name="count"/> documents, a named copy each and a profile.</summary>
    private static void MakeArchive(string root, int count, string tag)
    {
        using var store = ArchiveStore.Open(root, new FixedClock());
        File.WriteAllText(
            Path.Combine(root, ArchiveStore.ProfileFile),
            "{\"tag\":\"" + tag + "\"}"
        );
        for (var i = 0; i < count; i++)
        {
            var bytes = System.Text.Encoding.UTF8.GetBytes($"%PDF-1.4 {tag} {i}");
            var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
            File.WriteAllBytes(store.FullPath("originals/" + sha + ".pdf"), bytes);
            File.WriteAllBytes(store.FullPath($"named/{tag}-{i}.pdf"), bytes);
            store.Insert(
                new DocumentRow
                {
                    Sha256 = sha,
                    OriginalName = $"{tag}-{i}.pdf",
                    StoredPath = "originals/" + sha + ".pdf",
                    NamedPath = $"named/{tag}-{i}.pdf",
                    AddedAt = store.Now(),
                    Class = "invoice",
                    Direction = "expense",
                    Risk = 0.5,
                    Reviewed = i % 2 == 0,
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
        }
    }

    private string Backup(string root, int count, string tag)
    {
        MakeArchive(root, count, tag);
        var zip = Path.Combine(_dir, tag + ".zip");
        using var store = ArchiveStore.Open(root, new FixedClock());
        store.Backup(zip);
        return zip;
    }

    /// <summary>Every file below <paramref name="root"/> by relative path, with its SHA-256.</summary>
    private static SortedDictionary<string, string> Snapshot(string root)
    {
        SqliteConnection.ClearAllPools();
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            result[Path.GetRelativePath(root, f).Replace('\\', '/')] = Convert.ToHexStringLower(
                SHA256.HashData(File.ReadAllBytes(f))
            );
        }

        return result;
    }

    /// <summary>Folders next to the target other than the given ones (no staging or safety copy left behind).</summary>
    private string[] Leftovers(params string[] expected) =>
        [
            .. Directory
                .GetDirectories(_dir)
                .Select(Path.GetFileName)
                .OfType<string>()
                .Except(expected)
                .Order(StringComparer.Ordinal),
        ];

    /// <summary>Rewrites one entry of a zip.</summary>
    private static void Rewrite(string zipPath, string name, Func<byte[], byte[]> change)
    {
        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Update);
        var entry = zip.GetEntry(name)!;
        byte[] bytes;
        using (var s = entry.Open())
        using (var m = new MemoryStream())
        {
            s.CopyTo(m);
            bytes = m.ToArray();
        }

        entry.Delete();
        using var w = zip.CreateEntry(name).Open();
        w.Write(change(bytes));
    }

    /// <summary>Changes the database inside a backup with <paramref name="sql"/>.</summary>
    private void ChangeDatabase(string zipPath, string sql) =>
        Rewrite(zipPath, ArchiveStore.DatabaseFile, bytes =>
        {
            var tmp = Path.Combine(_dir, "change.db");
            File.WriteAllBytes(tmp, bytes);
            using (
                var db = new SqliteConnection(
                    new SqliteConnectionStringBuilder
                    {
                        DataSource = tmp,
                        Pooling = false,
                    }.ToString()
                )
            )
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = sql;
                cmd.ExecuteNonQuery();
            }

            var result = File.ReadAllBytes(tmp);
            File.Delete(tmp);
            return result;
        });

    [Fact]
    public void A_restored_archive_equals_the_backed_up_one()
    {
        var source = Path.Combine(_dir, "source");
        var zip = Backup(source, 3, "src");
        var info = ArchiveStore.VerifyBackup(zip);
        Assert.Equal(new BackupInfo(3, 3, 6, HasProfile: true), info);

        var target = Path.Combine(_dir, "target");
        using (var result = ArchiveStore.Restore(zip, target, clock: new FixedClock()))
        {
            Assert.Null(result.SafetyCopy);
            Assert.Equal(info, result.Backup);
            Assert.Equal(Path.GetFullPath(target), result.Store.Root);
            using var original = ArchiveStore.Open(source, new FixedClock());
            Assert.Equal(original.Documents(), result.Store.Documents());

            // The audit log goes on: everything up to the backup (its own entry comes after the
            // copy), then the restore.
            var log = result.Store.AuditLog();
            Assert.Equal(
                original.AuditLog().SkipLast(1).Select(e => (e.At, e.Action, e.DetailJson)),
                log.SkipLast(1).Select(e => (e.At, e.Action, e.DetailJson))
            );
            Assert.Equal("restored", log[^1].Action);
            Assert.Equal(
                "{\"backup\":\"src.zip\",\"documents\":3,\"schema\":3,\"safety_copy\":null}",
                log[^1].DetailJson
            );
        }

        // Every stored file and the profile, byte for byte.
        var restored = Snapshot(target);
        var expected = Snapshot(source);
        // The database differs by the audit entry of the restore (compared above).
        Assert.True(expected.Remove(ArchiveStore.DatabaseFile));
        Assert.True(restored.Remove(ArchiveStore.DatabaseFile));
        Assert.Equal(expected, restored);
        Assert.Contains(ArchiveStore.ProfileFile, restored.Keys);
        Assert.Equal(["source", "target"], Leftovers());
    }

    [Fact]
    public void An_empty_folder_is_used_and_a_folder_with_other_files_never()
    {
        var zip = Backup(Path.Combine(_dir, "source"), 1, "src");
        var empty = Path.Combine(_dir, "empty");
        Directory.CreateDirectory(empty);
        Assert.Equal(RestoreTargetKind.Empty, ArchiveStore.InspectTarget(empty).Kind);
        using (var result = ArchiveStore.Restore(zip, empty))
        {
            Assert.Single(result.Store.Documents());
        }

        var other = Path.Combine(_dir, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "notes.txt"), "mine");
        Assert.Equal(RestoreTargetKind.Other, ArchiveStore.InspectTarget(other).Kind);
        var e = Assert.Throws<BackupException>(() =>
            ArchiveStore.Restore(zip, other, replaceExisting: true).Dispose()
        );
        Assert.Equal(BackupProblem.TargetNotEmpty, e.Problem);
        Assert.Equal(["notes.txt"], Snapshot(other).Keys);
        Assert.Equal(["empty", "other", "source"], Leftovers());
    }

    [Fact]
    public void Replacing_an_archive_needs_consent_and_keeps_it_as_a_safety_copy()
    {
        var zip = Backup(Path.Combine(_dir, "source"), 2, "src");
        var current = Path.Combine(_dir, "Archiv");
        MakeArchive(current, 5, "cur");
        var before = Snapshot(current);
        var target = ArchiveStore.InspectTarget(current);
        Assert.Equal(RestoreTargetKind.Archive, target.Kind);
        Assert.Equal(5, target.Documents);

        // Without consent nothing happens.
        var refused = Assert.Throws<BackupException>(() =>
            ArchiveStore.Restore(zip, current).Dispose()
        );
        Assert.Equal(BackupProblem.TargetIsArchive, refused.Problem);
        Assert.Equal(before, Snapshot(current));

        using (
            var result = ArchiveStore.Restore(
                zip,
                current,
                replaceExisting: true,
                clock: new FixedClock()
            )
        )
        {
            Assert.Equal(2, result.Store.Documents().Count);
            var safety = Path.Combine(_dir, "Archiv.before-restore-20261229-093000");
            Assert.Equal(Path.GetFullPath(safety), result.SafetyCopy);
            Assert.Equal(
                "{\"backup\":\"src.zip\",\"documents\":2,\"schema\":3,\"safety_copy\":\"Archiv.before-restore-20261229-093000\"}",
                result.Store.AuditLog()[^1].DetailJson
            );
        }

        // The old archive is kept unchanged, byte for byte.
        Assert.Equal(before, Snapshot(Path.Combine(_dir, "Archiv.before-restore-20261229-093000")));
        Assert.Equal(["Archiv", "Archiv.before-restore-20261229-093000", "source"], Leftovers());

        // A second restore in the same second gets a safety copy of its own.
        using (var again = ArchiveStore.Restore(zip, current, true, new FixedClock()))
        {
            Assert.EndsWith(
                "Archiv.before-restore-20261229-093000-2",
                again.SafetyCopy,
                StringComparison.Ordinal
            );
        }
    }

    [Theory]
    [InlineData("Archiv")]
    [InlineData("Mein Archiv #1 (Ä?%20)")]
    public void An_archive_is_inspected_without_changing_it(string name)
    {
        // Windows allows no question mark in names.
        var root = Path.Combine(_dir, OperatingSystem.IsWindows() ? name.Replace('?', '!') : name);
        MakeArchive(root, 3, "cur");
        var before = Snapshot(root);
        var target = ArchiveStore.InspectTarget(root);
        Assert.Equal(
            new RestoreTarget(Path.GetFullPath(root), RestoreTargetKind.Archive, 3),
            target
        );
        Assert.Equal(before, Snapshot(root));
        Assert.Equal(RestoreTargetKind.Missing, ArchiveStore.InspectTarget(root + "-new").Kind);
    }

    [Fact]
    public void A_failure_after_unpacking_leaves_the_archive_as_it_was()
    {
        var zip = Backup(Path.Combine(_dir, "source"), 2, "src");
        var current = Path.Combine(_dir, "Archiv");
        MakeArchive(current, 4, "cur");
        var before = Snapshot(current);

        Assert.Throws<IOException>(() =>
            ArchiveStore.Restore(zip, current, true, new FailingClock()).Dispose()
        );
        Assert.Equal(before, Snapshot(current));
        Assert.Equal(["Archiv", "source"], Leftovers());

        // The same into a new folder: it is not created.
        Assert.Throws<IOException>(() =>
            ArchiveStore
                .Restore(zip, Path.Combine(_dir, "new"), false, new FailingClock())
                .Dispose()
        );
        Assert.Equal(["Archiv", "source"], Leftovers());
    }

    [Fact]
    public void A_damaged_backup_is_rejected_before_anything_changes()
    {
        var zip = Backup(Path.Combine(_dir, "source"), 2, "src");
        var current = Path.Combine(_dir, "Archiv");
        MakeArchive(current, 1, "cur");
        var before = Snapshot(current);

        // A changed original.
        string original;
        using (var z = ZipFile.OpenRead(zip))
        {
            original = z
                .Entries.First(x => x.FullName.StartsWith("originals/", StringComparison.Ordinal))
                .FullName;
        }

        Rewrite(zip, original, b => [.. b, (byte)'!']);
        var e = Assert.Throws<BackupException>(() => ArchiveStore.VerifyBackup(zip));
        Assert.Equal(BackupProblem.DamagedOriginal, e.Problem);
        Assert.NotNull(e.DocumentId);
        Assert.Throws<BackupException>(() => ArchiveStore.Restore(zip, current, true).Dispose());
        Assert.Equal(before, Snapshot(current));

        // A missing original.
        var missing = Backup(Path.Combine(_dir, "source2"), 1, "two");
        using (var z = ZipFile.Open(missing, ZipArchiveMode.Update))
        {
            z.Entries.First(x => x.FullName.StartsWith("originals/", StringComparison.Ordinal))
                .Delete();
        }

        Assert.Equal(
            BackupProblem.DamagedOriginal,
            Assert.Throws<BackupException>(() => ArchiveStore.VerifyBackup(missing)).Problem
        );

        // A database that is no longer consistent.
        var broken = Backup(Path.Combine(_dir, "source3"), 3, "three");
        Rewrite(broken, ArchiveStore.DatabaseFile, b =>
        {
            // Overwrite the second page (a table or index page) with garbage, header intact.
            var copy = b.ToArray();
            var pageSize = (copy[16] << 8) | copy[17];
            for (var i = pageSize; i < Math.Min(copy.Length, 2 * pageSize); i++)
            {
                copy[i] = 0x5A;
            }

            return copy;
        });
        var problem = Assert
            .Throws<BackupException>(() => ArchiveStore.VerifyBackup(broken))
            .Problem;
        Assert.True(problem is BackupProblem.DamagedDatabase or BackupProblem.NotABackup);
        Assert.Equal(before, Snapshot(current));
        Assert.Equal(["Archiv", "source", "source2", "source3"], Leftovers());
    }

    [Fact]
    public void A_backup_from_a_newer_version_is_rejected()
    {
        var zip = Backup(Path.Combine(_dir, "source"), 1, "src");
        ChangeDatabase(zip, "PRAGMA user_version = 99;");
        var e = Assert.Throws<BackupException>(() =>
            ArchiveStore.Restore(zip, Path.Combine(_dir, "target")).Dispose()
        );
        Assert.Equal(BackupProblem.NewerVersion, e.Problem);
        Assert.Equal(99, e.BackupVersion);
        Assert.Equal(ArchiveStore.Migrations()[^1].Version, e.KnownVersion);
        Assert.Equal(["source"], Leftovers());
    }

    [Fact]
    public void Foreign_files_are_not_backups()
    {
        var target = Path.Combine(_dir, "target");
        void Rejected(string zip) =>
            Assert.Equal(
                BackupProblem.NotABackup,
                Assert
                    .Throws<BackupException>(() => ArchiveStore.Restore(zip, target).Dispose())
                    .Problem
            );

        // Not a zip.
        var text = Path.Combine(_dir, "notes.zip");
        File.WriteAllText(text, "not a zip");
        Rejected(text);

        // A zip of something else.
        var photos = Path.Combine(_dir, "photos.zip");
        using (var z = ZipFile.Open(photos, ZipArchiveMode.Create))
        {
            using var w = new StreamWriter(z.CreateEntry("holiday.jpg").Open());
            w.Write("jpeg");
        }

        Rejected(photos);

        // A database that is not SQLite, and an SQLite database of another program.
        var fake = Backup(Path.Combine(_dir, "source"), 1, "src");
        Rewrite(fake, ArchiveStore.DatabaseFile, _ => "SQLite? no"u8.ToArray());
        Rejected(fake);
        var other = Backup(Path.Combine(_dir, "source2"), 0, "other");
        ChangeDatabase(other, "DROP TABLE audit_log;");
        Rejected(other);

        // An entry outside the archive's folders.
        var escape = Backup(Path.Combine(_dir, "source3"), 1, "escape");
        using (var z = ZipFile.Open(escape, ZipArchiveMode.Update))
        {
            using var w = new StreamWriter(z.CreateEntry("../outside.txt").Open());
            w.Write("x");
        }

        Rejected(escape);
        Assert.False(Directory.Exists(target));
        Assert.False(File.Exists(Path.Combine(_dir, "outside.txt")));
    }
}

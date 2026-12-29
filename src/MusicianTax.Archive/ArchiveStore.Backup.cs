using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace MusicianTax.Archive;

/// <summary>Why a backup cannot be restored (shown to the user in their language).</summary>
public enum BackupProblem
{
    /// <summary>Not a ZIP file, or not one written by <see cref="ArchiveStore.Backup"/>.</summary>
    NotABackup,

    /// <summary>Written by a newer version: its archive schema is unknown to this program.</summary>
    NewerVersion,

    /// <summary>The database in the backup fails SQLite's integrity check.</summary>
    DamagedDatabase,

    /// <summary>An original is missing from the backup or its SHA-256 differs from the database.</summary>
    DamagedOriginal,

    /// <summary>The target folder is not empty and is not an archive.</summary>
    TargetNotEmpty,

    /// <summary>The target folder holds an archive and replacing it was not asked for.</summary>
    TargetIsArchive,
}

/// <summary>A backup that cannot be restored; nothing was changed.</summary>
public sealed class BackupException : InvalidOperationException
{
    public BackupException() { }

    public BackupException(string message)
        : base(message) { }

    public BackupException(string message, Exception inner)
        : base(message, inner) { }

    public BackupException(BackupProblem problem, string message, Exception? inner = null)
        : base(message, inner)
    {
        Problem = problem;
    }

    public BackupProblem Problem { get; }

    /// <summary>The document whose original is missing or changed (<see cref="BackupProblem.DamagedOriginal"/>).</summary>
    public long? DocumentId { get; init; }

    /// <summary>The schema version of the backup (<see cref="BackupProblem.NewerVersion"/>).</summary>
    public int? BackupVersion { get; init; }

    /// <summary>The newest schema version this program knows (<see cref="BackupProblem.NewerVersion"/>).</summary>
    public int? KnownVersion { get; init; }

    /// <summary>The target folder (<see cref="BackupProblem.TargetNotEmpty"/>, <see cref="BackupProblem.TargetIsArchive"/>).</summary>
    public string? Folder { get; init; }
}

/// <summary>What a verified backup holds.</summary>
public sealed record BackupInfo(int SchemaVersion, int Documents, int Files, bool HasProfile);

/// <summary>What a folder chosen as the target of a restore holds.</summary>
public enum RestoreTargetKind
{
    /// <summary>The folder does not exist yet.</summary>
    Missing,

    /// <summary>The folder exists and is empty.</summary>
    Empty,

    /// <summary>The folder holds an archive (<c>archive.db</c>).</summary>
    Archive,

    /// <summary>The folder holds other files: it is never used for a restore.</summary>
    Other,
}

/// <summary>A target folder of a restore; <see cref="Documents"/> is null if the archive cannot be read.</summary>
public sealed record RestoreTarget(string Root, RestoreTargetKind Kind, int? Documents);

/// <summary>A finished restore: the restored archive (owned by the caller), what the backup held and the safety copy.</summary>
public sealed class RestoreResult(ArchiveStore store, BackupInfo backup, string? safetyCopy)
    : IDisposable
{
    public ArchiveStore Store { get; } = store;

    public BackupInfo Backup { get; } = backup;

    /// <summary>Where the replaced archive was moved, unchanged; null if none was replaced.</summary>
    public string? SafetyCopy { get; } = safetyCopy;

    public void Dispose() => Store.Dispose();
}

public sealed partial class ArchiveStore
{
    /// <summary>The folders of stored files, as in the backup.</summary>
    private static readonly string[] FileFolders = ["originals", "named"];

    /// <summary>
    /// A consistent copy of the database (SQLite online backup) plus every stored file and
    /// the profile, in one zip.
    /// </summary>
    public void Backup(string zipPath)
    {
        var tmp = zipPath + ".db.tmp";
        File.Delete(tmp);
        using (
            var target = new SqliteConnection(
                new SqliteConnectionStringBuilder { DataSource = tmp, Pooling = false }.ToString()
            )
        )
        {
            target.Open();
            _db.BackupDatabase(target);
        }

        File.Delete(zipPath);
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            zip.CreateEntryFromFile(tmp, DatabaseFile);
            if (File.Exists(Path.Combine(Root, ProfileFile)))
            {
                zip.CreateEntryFromFile(Path.Combine(Root, ProfileFile), ProfileFile);
            }

            foreach (var dir in FileFolders)
            {
                foreach (
                    var f in Directory
                        .GetFiles(Path.Combine(Root, dir))
                        .Order(StringComparer.Ordinal)
                )
                {
                    zip.CreateEntryFromFile(f, dir + "/" + Path.GetFileName(f));
                }
            }
        }

        File.Delete(tmp);
        Audit(
            null,
            "backup",
            $"{{\"documents\":{Documents().Count.ToString(CultureInfo.InvariantCulture)}}}"
        );
    }

    /// <summary>
    /// Checks a backup without changing anything: a zip with <c>archive.db</c>, the profile
    /// and files in <c>originals/</c> and <c>named/</c> only; a database that passes
    /// <c>PRAGMA integrity_check</c>, has the archive's tables and a schema this program
    /// knows; every original present with the SHA-256 the database records.
    /// </summary>
    /// <exception cref="BackupException">The backup cannot be restored.</exception>
    public static BackupInfo VerifyBackup(string zipPath)
    {
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            var entries = Entries(zip, zipPath);
            return VerifyDatabase(Read(entries[DatabaseFile]), zipPath, entries);
        }
        catch (InvalidDataException e)
        {
            // Not a zip, or an entry that cannot be unpacked.
            throw NotABackup(zipPath, e);
        }
    }

    /// <summary>The backup's entries by name; anything a backup does not hold makes it foreign.</summary>
    private static Dictionary<string, ZipArchiveEntry> Entries(ZipArchive zip, string zipPath)
    {
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var e in zip.Entries)
        {
            var name = e.FullName;
            if (name.EndsWith('/') && FileFolders.Contains(name[..^1], StringComparer.Ordinal))
            {
                continue; // a folder entry written by another zip tool
            }

            var slash = name.IndexOf('/', StringComparison.Ordinal);
            var allowed =
                name is DatabaseFile or ProfileFile
                || (
                    slash > 0
                    && FileFolders.Contains(name[..slash], StringComparer.Ordinal)
                    && name[(slash + 1)..] is { Length: > 0 } file
                    && file is not ("." or "..")
                    && file.IndexOfAny(['/', '\\', ':']) < 0
                );
            if (!allowed || !entries.TryAdd(name, e))
            {
                throw NotABackup(zipPath);
            }
        }

        return entries.ContainsKey(DatabaseFile) ? entries : throw NotABackup(zipPath);
    }

    private static byte[] Read(ZipArchiveEntry entry)
    {
        using var s = entry.Open();
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    /// <summary>
    /// The database of a backup, opened read-only in memory: nothing of the user's data is
    /// written to a temporary file. A WAL database is marked as a rollback-journal one in the
    /// copy (header bytes 18 and 19), which an in-memory database needs.
    /// </summary>
    private static SqliteConnection InMemory(byte[] database)
    {
        var db = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = ":memory:",
                Pooling = false,
            }.ToString()
        );
        db.Open();
        if (database.Length >= 100 && database[18] == 2 && database[19] == 2)
        {
            database[18] = 1;
            database[19] = 1;
        }

        // SQLite owns and frees the buffer (FREEONCLOSE), so it comes from sqlite3_malloc64.
        var buffer = raw.sqlite3_malloc64(Math.Max(database.Length, 1));
        if (buffer == IntPtr.Zero)
        {
            db.Dispose();
            throw new InvalidOperationException("Not enough memory for the backup's database.");
        }

        Marshal.Copy(database, 0, buffer, database.Length);
        var rc = raw.sqlite3_deserialize(
            db.Handle,
            "main",
            buffer,
            database.Length,
            Math.Max(database.Length, 1),
            raw.SQLITE_DESERIALIZE_FREEONCLOSE | raw.SQLITE_DESERIALIZE_READONLY
        );
        if (rc != raw.SQLITE_OK)
        {
            db.Dispose();
            throw new SqliteException("The backup's database cannot be opened.", rc);
        }

        return db;
    }

    private static BackupInfo VerifyDatabase(
        byte[] database,
        string zipPath,
        Dictionary<string, ZipArchiveEntry> entries
    )
    {
        int version;
        var documents = new List<(long Id, string Sha256, string StoredPath)>();
        try
        {
            using var db = InMemory(database);
            if ((string?)Query(db, "PRAGMA integrity_check;") != "ok")
            {
                throw new BackupException(
                    BackupProblem.DamagedDatabase,
                    "The database in the backup fails the integrity check."
                );
            }

            version = Convert.ToInt32(
                Query(db, "PRAGMA user_version;"),
                CultureInfo.InvariantCulture
            );
            var tables = Convert.ToInt32(
                Query(
                    db,
                    "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('documents', 'audit_log');"
                ),
                CultureInfo.InvariantCulture
            );
            if (version < 1 || tables != 2)
            {
                throw NotABackup(zipPath);
            }

            var known = Migrations()[^1].Version;
            if (version > known)
            {
                throw new BackupException(
                    BackupProblem.NewerVersion,
                    $"The backup was written by a newer version (schema {version}, this program knows {known})."
                )
                {
                    BackupVersion = version,
                    KnownVersion = known,
                };
            }

            using var cmd = db.CreateCommand();
            cmd.CommandText = "SELECT id, sha256, stored_path FROM documents ORDER BY id;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                documents.Add((r.GetInt64(0), r.GetString(1), r.GetString(2)));
            }
        }
        catch (SqliteException e)
        {
            // Not an SQLite database at all, or one without the archive's columns.
            throw NotABackup(zipPath, e);
        }

        foreach (var (id, sha256, storedPath) in documents)
        {
            if (
                !entries.TryGetValue(storedPath, out var entry)
                || !storedPath.StartsWith("originals/", StringComparison.Ordinal)
                || Sha256(entry) != sha256
            )
            {
                throw DamagedOriginal(id);
            }
        }

        return new BackupInfo(
            version,
            documents.Count,
            entries.Keys.Count(k => k.Contains('/', StringComparison.Ordinal)),
            entries.ContainsKey(ProfileFile)
        );
    }

    private static string Sha256(ZipArchiveEntry entry)
    {
        using var s = entry.Open();
        return Convert.ToHexStringLower(SHA256.HashData(s));
    }

    /// <summary>
    /// A read-only connection that writes nothing next to the file (no <c>-wal</c> or
    /// <c>-shm</c>): the database is opened as immutable.
    /// </summary>
    private static SqliteConnection ReadOnly(string file) =>
        new(
            new SqliteConnectionStringBuilder
            {
                DataSource = SqliteUri(file) + "?immutable=1",
                Mode = SqliteOpenMode.ReadOnly,
                Pooling = false,
            }.ToString()
        );

    /// <summary>An SQLite URI filename (<c>file:/path</c>) with the characters that URIs reserve escaped.</summary>
    private static string SqliteUri(string file)
    {
        var path = Path.GetFullPath(file)
            .Replace('\\', '/')
            .Replace("%", "%25", StringComparison.Ordinal)
            .Replace("?", "%3f", StringComparison.Ordinal)
            .Replace("#", "%23", StringComparison.Ordinal);
        return "file:" + (path.StartsWith('/') ? "" : "/") + path;
    }

    private static object? Query(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    private static BackupException NotABackup(string zipPath, Exception? inner = null) =>
        new(BackupProblem.NotABackup, $"{zipPath} is not a backup of an archive.", inner);

    private static BackupException DamagedOriginal(long id) =>
        new(BackupProblem.DamagedOriginal, $"The original of document {id} is missing or changed.")
        {
            DocumentId = id,
        };

    /// <summary>What <paramref name="root"/> holds; reads an archive's document count without changing it.</summary>
    public static RestoreTarget InspectTarget(string root)
    {
        var full = Path.GetFullPath(root);
        if (!Directory.Exists(full))
        {
            return new RestoreTarget(full, RestoreTargetKind.Missing, null);
        }

        if (!Directory.EnumerateFileSystemEntries(full).Any())
        {
            return new RestoreTarget(full, RestoreTargetKind.Empty, null);
        }

        var dbFile = Path.Combine(full, DatabaseFile);
        if (!File.Exists(dbFile))
        {
            return new RestoreTarget(full, RestoreTargetKind.Other, null);
        }

        int? count = null;
        try
        {
            using var db = ReadOnly(dbFile);
            db.Open();
            count = Convert.ToInt32(
                Query(db, "SELECT COUNT(*) FROM documents;"),
                CultureInfo.InvariantCulture
            );
        }
        catch (SqliteException)
        {
            // An archive that cannot be read is still an archive: it is replaced only on request.
        }

        return new RestoreTarget(full, RestoreTargetKind.Archive, count);
    }

    /// <summary>
    /// Restores a backup into <paramref name="targetRoot"/>, a new or empty folder or, with
    /// <paramref name="replaceExisting"/>, an archive. Nothing is touched before the backup is
    /// verified (<see cref="VerifyBackup"/>). The backup is unpacked into a staging folder next
    /// to the target, opened (older schemas are migrated), checked again on disk and the
    /// restore is written to its audit log; only then does it take the target's place by
    /// renaming. A replaced archive is first renamed, unchanged, to a safety copy next to it
    /// (<c>&lt;name&gt;.before-restore-&lt;time&gt;</c>), and renamed back if the last step
    /// fails. So the target holds either the old archive or the complete restored one, never
    /// a part. A folder with other files is never used.
    /// </summary>
    /// <exception cref="BackupException">The backup or the target cannot be used; nothing was changed.</exception>
    public static RestoreResult Restore(
        string zipPath,
        string targetRoot,
        bool replaceExisting = false,
        TimeProvider? clock = null
    )
    {
        clock ??= TimeProvider.System;
        var target = InspectTarget(targetRoot);
        CheckTarget(target, replaceExisting);
        var info = VerifyBackup(zipPath);
        var parent = Path.GetDirectoryName(target.Root)
            ?? throw new ArgumentException(
                "A restore needs a folder inside another one.",
                nameof(targetRoot)
            );
        Directory.CreateDirectory(parent);
        var name = Path.GetFileName(target.Root);
        var stamp = clock.GetLocalNow().ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var staging = Unused(Path.Combine(parent, $".{name}.restoring-{stamp}"));
        var safety =
            target.Kind == RestoreTargetKind.Archive
                ? Unused(Path.Combine(parent, $"{name}.before-restore-{stamp}"))
                : null;
        try
        {
            Unpack(zipPath, staging);
            using (var store = Open(staging, clock))
            {
                store.VerifyOnDisk();
                store.Audit(
                    null,
                    "restored",
                    System.Text.Json.JsonSerializer.Serialize(
                        new Dictionary<string, object?>
                        {
                            ["backup"] = Path.GetFileName(zipPath),
                            ["documents"] = info.Documents,
                            ["schema"] = info.SchemaVersion,
                            ["safety_copy"] = safety is null ? null : Path.GetFileName(safety),
                        }
                    )
                );
            }

            // The target may have changed while the backup was checked.
            CheckTarget(InspectTarget(target.Root), replaceExisting);
            if (safety is not null)
            {
                Directory.Move(target.Root, safety);
                try
                {
                    Directory.Move(staging, target.Root);
                }
                catch
                {
                    Directory.Move(safety, target.Root);
                    throw;
                }
            }
            else
            {
                if (Directory.Exists(target.Root))
                {
                    Directory.Delete(target.Root); // empty: checked above
                }

                Directory.Move(staging, target.Root);
            }
        }
        catch
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(staging))
            {
                try
                {
                    Directory.Delete(staging, recursive: true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // Left behind as a hidden folder; the target is unchanged.
                }
            }

            throw;
        }

        return new RestoreResult(Open(target.Root, clock), info, safety);
    }

    private static void CheckTarget(RestoreTarget target, bool replaceExisting)
    {
        switch (target.Kind)
        {
            case RestoreTargetKind.Other:
                throw new BackupException(
                    BackupProblem.TargetNotEmpty,
                    $"{target.Root} is neither empty nor an archive."
                )
                {
                    Folder = target.Root,
                };
            case RestoreTargetKind.Archive when !replaceExisting:
                throw new BackupException(
                    BackupProblem.TargetIsArchive,
                    $"{target.Root} holds an archive; replacing it must be asked for (--replace)."
                )
                {
                    Folder = target.Root,
                };
        }
    }

    /// <summary><paramref name="path"/>, or with a number appended if it exists.</summary>
    private static string Unused(string path)
    {
        var result = path;
        for (var i = 2; Directory.Exists(result) || File.Exists(result); i++)
        {
            result = path + "-" + i.ToString(CultureInfo.InvariantCulture);
        }

        return result;
    }

    /// <summary>Unpacks a verified backup into a new folder.</summary>
    private static void Unpack(string zipPath, string root)
    {
        Directory.CreateDirectory(root);
        var full = Path.GetFullPath(root) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var e in Entries(zip, zipPath).Values)
        {
            var dest = Path.GetFullPath(Path.Combine(root, e.FullName));
            if (!dest.StartsWith(full, StringComparison.Ordinal))
            {
                throw NotABackup(zipPath);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            e.ExtractToFile(dest);
        }
    }

    /// <summary>SQLite integrity check and every original's SHA-256 against the database.</summary>
    private void VerifyOnDisk()
    {
        if ((string?)Scalar("PRAGMA integrity_check;") != "ok")
        {
            throw new BackupException(
                BackupProblem.DamagedDatabase,
                "The restored database fails the integrity check."
            );
        }

        foreach (var d in Documents())
        {
            var path = FullPath(d.StoredPath);
            if (
                !File.Exists(path)
                || Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))) != d.Sha256
            )
            {
                throw DamagedOriginal(d.Id);
            }
        }
    }
}

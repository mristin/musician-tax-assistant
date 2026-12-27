using System.Globalization;
using System.IO.Compression;
using Microsoft.Data.Sqlite;
using MusicianTax.Schema;

namespace MusicianTax.Archive;

/// <summary>One stored document (DESIGN.md §7.10.2).</summary>
public sealed record DocumentRow
{
    public long Id { get; init; }

    public required string Sha256 { get; init; }

    public required string OriginalName { get; init; }

    /// <summary>Relative to the archive root, with forward slashes.</summary>
    public required string StoredPath { get; init; }

    public string? NamedPath { get; init; }

    public required string AddedAt { get; init; }

    public required string Class { get; init; }

    public required string Direction { get; init; }

    public required double Risk { get; init; }

    public required bool Reviewed { get; init; }

    public string? TemplateId { get; init; }

    public required string ClassifierVersion { get; init; }

    public required string ExtractorVersion { get; init; }

    public required string IngestedJson { get; init; }

    public required string ClassificationJson { get; init; }

    public required string ExtractionJson { get; init; }

    public required string ConstraintsJson { get; init; }

    public required string FieldsJson { get; init; }

    public required string Fingerprint { get; init; }

    public DocumentFields Fields =>
        System.Text.Json.JsonSerializer.Deserialize<DocumentFields>(FieldsJson, Json.Compact)!;
}

/// <summary>One entry of the audit log.</summary>
public sealed record AuditEntry(
    long Id,
    string At,
    long? DocumentId,
    string Action,
    string DetailJson
);

/// <summary>
/// The archive on disk: <c>archive.db</c> (SQLite, foreign keys on, WAL, numbered
/// migrations), <c>originals/</c> (files as added, named by SHA-256) and <c>named/</c>
/// (derived copies with readable names). Originals are never changed.
/// </summary>
public sealed class ArchiveStore : IDisposable
{
    public const string DatabaseFile = "archive.db";

    private readonly SqliteConnection _db;
    private readonly TimeProvider _clock;

    public string Root { get; }

    private ArchiveStore(string root, TimeProvider clock)
    {
        Root = Path.GetFullPath(root);
        _clock = clock;
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Path.Combine(Root, "originals"));
        Directory.CreateDirectory(Path.Combine(Root, "named"));
        _db = new SqliteConnection(
            new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(Root, DatabaseFile),
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false,
            }.ToString()
        );
        _db.Open();
        Execute("PRAGMA foreign_keys = ON; PRAGMA journal_mode = WAL;");
        Migrate();
    }

    public static ArchiveStore Open(string root, TimeProvider? clock = null) =>
        new(root, clock ?? TimeProvider.System);

    public static IReadOnlyList<(int Version, string Name, string Sql)> Migrations()
    {
        var asm = typeof(ArchiveStore).Assembly;
        return
        [
            .. asm.GetManifestResourceNames()
                .Where(n => n.EndsWith(".sql", StringComparison.Ordinal))
                .Select(n =>
                {
                    var file = n[
                        (
                            n.IndexOf("Migrations.", StringComparison.Ordinal)
                            + "Migrations.".Length
                        )..
                    ];
                    using var s = asm.GetManifestResourceStream(n)!;
                    using var r = new StreamReader(s);
                    return (
                        int.Parse(file[..4], CultureInfo.InvariantCulture),
                        file,
                        r.ReadToEnd()
                    );
                })
                .OrderBy(m => m.Item1),
        ];
    }

    public int SchemaVersion =>
        Convert.ToInt32(Scalar("PRAGMA user_version;"), CultureInfo.InvariantCulture);

    private void Migrate()
    {
        var current = SchemaVersion;
        var all = Migrations();
        if (all.Count > 0 && current > all[^1].Version)
        {
            throw new InvalidOperationException(
                $"The archive was written by a newer version (schema {current}, this program knows {all[^1].Version})."
            );
        }

        foreach (var (version, name, sql) in all.Where(m => m.Version > current))
        {
            using var tx = _db.BeginTransaction();
            Execute(sql, tx);
            Execute($"PRAGMA user_version = {version.ToString(CultureInfo.InvariantCulture)};", tx);
            tx.Commit();
            Audit(null, "migrated", $"{{\"migration\":\"{name}\"}}");
        }
    }

    private void Execute(string sql, SqliteTransaction? tx = null)
    {
        using var cmd = _db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private object? Scalar(string sql)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = sql;
        return cmd.ExecuteScalar();
    }

    public string Now() =>
        _clock.GetUtcNow().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    public void Audit(
        long? documentId,
        string action,
        string detailJson,
        SqliteTransaction? tx = null
    )
    {
        using var cmd = _db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            "INSERT INTO audit_log (at, document_id, action, detail_json) VALUES ($at, $doc, $action, $detail);";
        cmd.Parameters.AddWithValue("$at", Now());
        cmd.Parameters.AddWithValue("$doc", (object?)documentId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$action", action);
        cmd.Parameters.AddWithValue("$detail", detailJson);
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<AuditEntry> AuditLog(long? documentId = null)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = documentId is null
            ? "SELECT id, at, document_id, action, detail_json FROM audit_log ORDER BY id;"
            : "SELECT id, at, document_id, action, detail_json FROM audit_log WHERE document_id = $doc ORDER BY id;";
        if (documentId is { } d)
        {
            cmd.Parameters.AddWithValue("$doc", d);
        }

        using var r = cmd.ExecuteReader();
        var result = new List<AuditEntry>();
        while (r.Read())
        {
            result.Add(
                new AuditEntry(
                    r.GetInt64(0),
                    r.GetString(1),
                    r.IsDBNull(2) ? null : r.GetInt64(2),
                    r.GetString(3),
                    r.GetString(4)
                )
            );
        }

        return result;
    }

    private static readonly string[] Columns =
    [
        "sha256",
        "original_name",
        "stored_path",
        "named_path",
        "added_at",
        "class",
        "direction",
        "risk",
        "reviewed",
        "template_id",
        "classifier_version",
        "extractor_version",
        "ingested_json",
        "classification_json",
        "extraction_json",
        "constraints_json",
        "fields_json",
        "fingerprint",
    ];

    private static void Bind(SqliteCommand cmd, DocumentRow d)
    {
        object?[] values =
        [
            d.Sha256,
            d.OriginalName,
            d.StoredPath,
            d.NamedPath,
            d.AddedAt,
            d.Class,
            d.Direction,
            d.Risk,
            d.Reviewed ? 1 : 0,
            d.TemplateId,
            d.ClassifierVersion,
            d.ExtractorVersion,
            d.IngestedJson,
            d.ClassificationJson,
            d.ExtractionJson,
            d.ConstraintsJson,
            d.FieldsJson,
            d.Fingerprint,
        ];
        for (var i = 0; i < Columns.Length; i++)
        {
            cmd.Parameters.AddWithValue("$" + Columns[i], values[i] ?? DBNull.Value);
        }
    }

    public long Insert(DocumentRow d, string auditDetailJson)
    {
        using var tx = _db.BeginTransaction();
        using var cmd = _db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            $"INSERT INTO documents ({string.Join(", ", Columns)}) VALUES ({string.Join(", ", Columns.Select(c => "$" + c))}) RETURNING id;";
        Bind(cmd, d);
        var id = (long)cmd.ExecuteScalar()!;
        Audit(id, "added", auditDetailJson, tx);
        tx.Commit();
        return id;
    }

    public void Update(DocumentRow d, string action, string auditDetailJson)
    {
        using var tx = _db.BeginTransaction();
        using var cmd = _db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText =
            $"UPDATE documents SET {string.Join(", ", Columns.Select(c => c + " = $" + c))} WHERE id = $id;";
        Bind(cmd, d);
        cmd.Parameters.AddWithValue("$id", d.Id);
        if (cmd.ExecuteNonQuery() != 1)
        {
            throw new InvalidOperationException($"No document {d.Id}.");
        }

        Audit(d.Id, action, auditDetailJson, tx);
        tx.Commit();
    }

    private static DocumentRow Read(SqliteDataReader r) =>
        new()
        {
            Id = r.GetInt64(0),
            Sha256 = r.GetString(1),
            OriginalName = r.GetString(2),
            StoredPath = r.GetString(3),
            NamedPath = r.IsDBNull(4) ? null : r.GetString(4),
            AddedAt = r.GetString(5),
            Class = r.GetString(6),
            Direction = r.GetString(7),
            Risk = r.GetDouble(8),
            Reviewed = r.GetInt64(9) != 0,
            TemplateId = r.IsDBNull(10) ? null : r.GetString(10),
            ClassifierVersion = r.GetString(11),
            ExtractorVersion = r.GetString(12),
            IngestedJson = r.GetString(13),
            ClassificationJson = r.GetString(14),
            ExtractionJson = r.GetString(15),
            ConstraintsJson = r.GetString(16),
            FieldsJson = r.GetString(17),
            Fingerprint = r.GetString(18),
        };

    private List<DocumentRow> Query(string where, Action<SqliteCommand>? bind = null)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText =
            $"SELECT id, {string.Join(", ", Columns)} FROM documents {where} ORDER BY id;";
        bind?.Invoke(cmd);
        using var r = cmd.ExecuteReader();
        var result = new List<DocumentRow>();
        while (r.Read())
        {
            result.Add(Read(r));
        }

        return result;
    }

    public IReadOnlyList<DocumentRow> Documents() => Query("");

    public DocumentRow? Document(long id) =>
        Query("WHERE id = $id", c => c.Parameters.AddWithValue("$id", id)).FirstOrDefault();

    public DocumentRow? BySha256(string sha) =>
        Query("WHERE sha256 = $sha", c => c.Parameters.AddWithValue("$sha", sha)).FirstOrDefault();

    public void SaveTemplate(DocumentTemplate t)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText =
            "INSERT OR REPLACE INTO templates (id, version, json) VALUES ($id, $v, $json);";
        cmd.Parameters.AddWithValue("$id", t.Id);
        cmd.Parameters.AddWithValue("$v", t.Version);
        cmd.Parameters.AddWithValue("$json", System.Text.Encoding.UTF8.GetString(Json.ToBytes(t)));
        cmd.ExecuteNonQuery();
    }

    /// <summary>The newest version of every template.</summary>
    public IReadOnlyList<DocumentTemplate> Templates()
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText =
            "SELECT json FROM templates t WHERE version = (SELECT MAX(version) FROM templates u WHERE u.id = t.id) ORDER BY id;";
        using var r = cmd.ExecuteReader();
        var result = new List<DocumentTemplate>();
        while (r.Read())
        {
            result.Add(
                System.Text.Json.JsonSerializer.Deserialize<DocumentTemplate>(
                    r.GetString(0),
                    Json.Compact
                )!
            );
        }

        return result;
    }

    public string FullPath(string relative) =>
        Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>
    /// A consistent copy of the database (SQLite online backup) plus every stored file, in
    /// one zip.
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
            foreach (var dir in new[] { "originals", "named" })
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
    /// Restores a backup into an empty directory and verifies it: SQLite integrity check, and
    /// every original's SHA-256 against the database.
    /// </summary>
    public static ArchiveStore Restore(
        string zipPath,
        string targetRoot,
        TimeProvider? clock = null
    )
    {
        if (Directory.Exists(targetRoot) && Directory.EnumerateFileSystemEntries(targetRoot).Any())
        {
            throw new InvalidOperationException("Restore needs an empty directory.");
        }

        Directory.CreateDirectory(targetRoot);
        var full = Path.GetFullPath(targetRoot) + Path.DirectorySeparatorChar;
        using (var zip = ZipFile.OpenRead(zipPath))
        {
            foreach (var e in zip.Entries)
            {
                var dest = Path.GetFullPath(Path.Combine(targetRoot, e.FullName));
                if (!dest.StartsWith(full, StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "The backup contains a path outside the archive."
                    );
                }

                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                e.ExtractToFile(dest);
            }
        }

        var store = Open(targetRoot, clock);
        if ((string?)store.Scalar("PRAGMA integrity_check;") != "ok")
        {
            store.Dispose();
            throw new InvalidOperationException("The restored database fails the integrity check.");
        }

        foreach (var d in store.Documents())
        {
            var path = store.FullPath(d.StoredPath);
            if (
                !File.Exists(path)
                || Convert.ToHexStringLower(
                    System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))
                ) != d.Sha256
            )
            {
                store.Dispose();
                throw new InvalidOperationException(
                    $"The original of document {d.Id} is missing or changed."
                );
            }
        }

        store.Audit(null, "restored", "{}");
        return store;
    }

    public void Dispose() => _db.Dispose();
}

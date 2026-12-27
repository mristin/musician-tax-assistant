using System.Globalization;
using MusicianTax.Archive;
using MusicianTax.Classification;
using MusicianTax.Extraction;
using MusicianTax.Schema;
using MusicianTax.Uncertainty;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax archive</c> commands (DESIGN.md §7.10.6).</summary>
internal static class ArchiveCommands
{
    private static string Models(Args a, string option, string name) =>
        a.Optional(option) ?? Path.Combine(Program.FindRoot(), "models", name);

    private static int WithService(Args a, string root, Func<ArchiveStore, ArchiveService, int> run)
    {
        using var store = ArchiveStore.Open(root);
        using var classifier = ClassifierModel.Load(
            Models(a, "--classifier", "doc-classifier"),
            useFusion: true
        );
        using var extractor = ExtractorModel.Load(Models(a, "--extractor", "field-extractor"));
        var calibrationFile = Path.Combine(Models(a, "--calibration", "calibration"), "model.json");
        var calibration = File.Exists(calibrationFile)
            ? Json.Read<CalibrationModel>(calibrationFile)
            : null;
        if (
            calibration is not null
            && (
                calibration.ClassifierVersion != classifier.Spec.ModelVersion
                || calibration.ExtractorVersion != extractor.Spec.ModelVersion
            )
        )
        {
            calibration = null;
        }

        var profileFile = Path.Combine(root, "profile.json");
        var profile = File.Exists(profileFile) ? Json.Read<UserProfile>(profileFile) : null;
        var service = new ArchiveService(
            store,
            classifier,
            extractor,
            calibration,
            IngestCommands.Options(a),
            profile
        );
        return run(store, service);
    }

    public static int Init(Args a)
    {
        using var store = ArchiveStore.Open(a.Positional(0));
        Console.WriteLine($"archive at {store.Root}, schema {store.SchemaVersion}");
        return 0;
    }

    public static int Add(Args a) => WithService(a, a.Positional(0), (_, service) =>
        {
            for (var i = 1; i < a.PositionalCount; i++)
            {
                var path = a.Positional(i);
                var r = service.Add(File.ReadAllBytes(path), Path.GetFileName(path));
                Console.WriteLine(
                    r.Duplicate
                        ? $"{r.Document.Id}: already in the archive ({Path.GetFileName(path)})"
                        : $"{r.Document.Id}: {r.Document.Class}, risk {r.Document.Risk.ToString("0.00", CultureInfo.InvariantCulture)} → {r.Document.NamedPath}"
                );
            }

            return 0;
        });

    public static int List(Args a)
    {
        using var store = ArchiveStore.Open(a.Positional(0));
        var docs = store.Documents();
        var order = a.Flag("--by-risk")
            ? docs.OrderByDescending(d => d.Reviewed ? -1 : d.Risk).ThenBy(d => d.Id)
            : docs.OrderBy(d => d.Id);
        foreach (var d in order)
        {
            Console.WriteLine(
                $"{d.Id, 5}  {(d.Reviewed ? "reviewed" : "risk " + d.Risk.ToString("0.00", CultureInfo.InvariantCulture)), -9}  {d.Class, -17} {d.NamedPath}"
            );
        }

        return 0;
    }

    public static int Show(Args a)
    {
        using var store = ArchiveStore.Open(a.Positional(0));
        var d = store.Document(long.Parse(a.Positional(1), CultureInfo.InvariantCulture))
            ?? throw new UsageException("No such document.");
        using var stdout = Console.OpenStandardOutput();
        stdout.Write(System.Text.Encoding.UTF8.GetBytes(d.FieldsJson));
        return 0;
    }

    public static int Correct(Args a) => WithService(a, a.Positional(0), (_, service) =>
        {
            var id = long.Parse(a.Positional(1), CultureInfo.InvariantCulture);
            var changes = a.All("--set")
                .Select(s => s.Split('=', 2))
                .Select(p =>
                    p.Length == 2 ? (p[0], p[1]) : throw new UsageException("--set field=value")
                )
                .ToList();
            var d = service.Correct(id, changes);
            Console.WriteLine($"{d.Id}: reviewed, template {d.TemplateId} → {d.NamedPath}");
            return 0;
        });

    public static int Export(Args a) => WithService(a, a.Positional(0), (_, service) =>
        {
            service.Export(a.Positional(1));
            Console.WriteLine($"→ {a.Positional(1)}");
            return 0;
        });

    public static int Backup(Args a)
    {
        using var store = ArchiveStore.Open(a.Positional(0));
        store.Backup(a.Positional(1));
        Console.WriteLine($"→ {a.Positional(1)}");
        return 0;
    }

    public static int Restore(Args a)
    {
        using var store = ArchiveStore.Restore(a.Positional(0), a.Positional(1));
        Console.WriteLine(
            $"{store.Documents().Count} documents restored and verified → {store.Root}"
        );
        return 0;
    }

    public static int Audit(Args a)
    {
        using var store = ArchiveStore.Open(a.Positional(0));
        foreach (var e in store.AuditLog())
        {
            Console.WriteLine(
                $"{e.At}  {e.DocumentId?.ToString(CultureInfo.InvariantCulture) ?? "-", 5}  {e.Action, -18} {e.DetailJson}"
            );
        }

        return 0;
    }
}

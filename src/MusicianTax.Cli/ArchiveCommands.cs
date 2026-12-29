using System.Globalization;
using MusicianTax.Archive;
using MusicianTax.Schema;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax archive</c> commands (DESIGN.md §7.10.6).</summary>
internal static class ArchiveCommands
{
    /// <summary>The model locations from the command line (the repository's <c>models/</c> by default).</summary>
    internal static ModelPaths Paths(Args a) =>
        new()
        {
            ModelsDir = Program.ModelsDir(),
            ClassifierDir = a.Optional("--classifier"),
            ExtractorDir = a.Optional("--extractor"),
            CalibrationDir = a.Optional("--calibration"),
            ReconcilerDir = a.Optional("--reconciler"),
        };

    private static int WithService(Args a, string root, Func<ArchiveStore, ArchiveService, int> run)
    {
        using var store = ArchiveStore.Open(root);
        using var models = ArchiveModels.Load(Paths(a), IngestCommands.Options(a));
        return run(store, models.Service(store));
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
            var d = service.Correct(id, changes, businessShare: a.Optional("--business-share"));
            Console.WriteLine($"{d.Id}: reviewed, template {d.TemplateId} → {d.NamedPath}");
            if (d.BusinessShare is { } share)
            {
                Console.WriteLine(
                    $"business share {share.ToString(CultureInfo.InvariantCulture)} %: only this share counts in the tax draft"
                );
            }

            return 0;
        });

    /// <summary>
    /// Lists a document's line items with their doubts or, with <c>--edit</c>, <c>--add</c>
    /// and <c>--delete</c>, corrects them (D43): the document becomes reviewed like after
    /// <c>correct</c>. Lines are numbered from 1 as listed; added lines go to the end.
    /// </summary>
    public static int Lines(Args a) => WithService(a, a.Positional(0), (store, service) =>
        {
            var id = long.Parse(a.Positional(1), CultureInfo.InvariantCulture);
            var row = store.Document(id) ?? throw new UsageException("No such document.");
            var count = row.Fields.LineItems.Count;
            static (string Column, string Text) Pair(string s)
            {
                var p = s.Split('=', 2);
                var columns = LineColumns.Values.Append(LineColumns.Purpose);
                return p.Length == 2 && columns.Contains(p[0])
                    ? (p[0], p[1])
                    : throw new UsageException(
                        $"Expected <column>=<value> with a column of {string.Join(", ", columns)}: {s}"
                    );
            }

            int Number(string s) =>
                int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n)
                && n >= 1
                && n <= count
                    ? n - 1
                    : throw new UsageException($"No line {s} (the document has {count}).");

            var edits = a.All("--edit");
            var adds = a.All("--add");
            var deletes = a.All("--delete").Select(Number).ToHashSet();
            if (edits.Count + adds.Count + deletes.Count > 0)
            {
                var inputs = Enumerable
                    .Range(0, count)
                    .Select(i => new LineItemInput
                    {
                        Source = i,
                        Purpose = row.LinePurposes is { } p && i < p.Count ? p[i] : null,
                    })
                    .ToList();
                foreach (var edit in edits)
                {
                    var colon = edit.IndexOf(':', StringComparison.Ordinal);
                    if (colon < 0)
                    {
                        throw new UsageException("--edit <line>:<column>=<value>");
                    }

                    var line = Number(edit[..colon]);
                    var (column, text) = Pair(edit[(colon + 1)..]);
                    inputs[line] = inputs[line].With(column, text);
                }

                inputs = [.. inputs.Where(i => !deletes.Contains(i.Source!.Value))];
                foreach (var add in adds)
                {
                    inputs.Add(
                        add.Split(';', StringSplitOptions.RemoveEmptyEntries)
                            .Select(Pair)
                            .Aggregate(new LineItemInput(), (x, p) => x.With(p.Column, p.Text))
                    );
                }

                var preview = LineItemCorrections.Apply(row.Fields, row.LinePurposes, inputs);
                if (preview.Errors.Count > 0)
                {
                    foreach (var e in preview.Errors)
                    {
                        Console.Error.WriteLine(e.Message);
                    }

                    return 1;
                }

                row = service.Correct(id, [], inputs);
                Console.WriteLine($"{row.Id}: line items corrected, reviewed → {row.NamedPath}");
            }

            var purposes = row.LinePurposes;
            foreach (var (l, i) in row.Fields.LineItems.Select((l, i) => (l, i)))
            {
                static string T<TV>(FieldValue<TV> v) =>
                    v is FieldValue<TV>.Present p
                        ? (p.VisibleText.Length > 0 ? p.VisibleText : p.Value?.ToString() ?? "")
                        : "–";
                var purpose = purposes is not null && i < purposes.Count ? purposes[i] : null;
                Console.WriteLine(
                    $"{i + 1, 3}  {T(l.Description)} | {T(l.Quantity)} × {T(l.UnitPrice)} | {T(l.VatRate)} | {T(l.LineTotal)}{(purpose is null ? "" : " | " + purpose)}"
                );
            }

            foreach (var w in LineItemCorrections.Check(row.Fields))
            {
                Console.WriteLine($"warning: {w.Message}");
            }

            return 0;
        });

    public static int SetClass(Args a) => WithService(a, a.Positional(0), (_, service) =>
        {
            var d = service.SetClass(
                long.Parse(a.Positional(1), CultureInfo.InvariantCulture),
                a.Positional(2)
            );
            Console.WriteLine(
                $"{d.Id}: {d.Class}, risk {d.Risk.ToString("0.00", CultureInfo.InvariantCulture)} → {d.NamedPath}"
            );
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

    /// <summary>
    /// Verifies the backup, then restores it into a new or empty folder or, with
    /// <c>--replace</c>, in place of an archive, which is kept as a safety copy.
    /// </summary>
    public static int Restore(Args a)
    {
        RestoreResult restored;
        try
        {
            restored = ArchiveStore.Restore(
                a.Positional(0),
                a.Positional(1),
                replaceExisting: a.Flag("--replace")
            );
        }
        catch (BackupException e)
        {
            Console.Error.WriteLine($"Not restored, nothing was changed: {e.Message}");
            return 1;
        }

        using var result = restored;
        Console.WriteLine(
            $"{result.Store.Documents().Count} documents restored and verified → {result.Store.Root}"
        );
        if (result.SafetyCopy is { } safety)
        {
            Console.WriteLine($"The previous archive is kept unchanged in {safety}");
        }

        return 0;
    }

    /// <summary>
    /// Prints the archive's user profile and its doubts or, with <c>--name</c>,
    /// <c>--iban</c>, <c>--vat-id</c> or <c>--tax-number</c>, replaces that list with the
    /// values given (an empty value empties it) and saves the profile (D44): checked, audited,
    /// and the unreviewed documents decided again with it.
    /// </summary>
    public static int Profile(Args a)
    {
        var root = a.Positional(0);
        UserProfile? current;
        using (var store = ArchiveStore.Open(root))
        {
            current = ProfileEditing.Read(store.Root);
        }

        var options = new[]
        {
            ("--name", ProfileFields.Names),
            ("--iban", ProfileFields.Ibans),
            ("--vat-id", ProfileFields.VatIds),
            ("--tax-number", ProfileFields.TaxNumbers),
        };
        if (options.All(o => a.All(o.Item1).Count == 0))
        {
            if (current is null)
            {
                Console.WriteLine("no profile (profile.json) yet");
                return 0;
            }

            Print(current, ProfileEditing.Check(current).Warnings);
            return 0;
        }

        var start = current ?? new UserProfile();
        IReadOnlyList<string> List(string option, string field) =>
            a.All(option) is { Count: > 0 } given ? given : ProfileFields.Of(start, field);
        var input = start with
        {
            Names = List("--name", ProfileFields.Names),
            Ibans = List("--iban", ProfileFields.Ibans),
            VatIds = List("--vat-id", ProfileFields.VatIds),
            TaxNumbers = List("--tax-number", ProfileFields.TaxNumbers),
        };
        var check = ProfileEditing.Check(input);
        if (check.Errors.Count > 0)
        {
            foreach (var e in check.Errors)
            {
                Console.Error.WriteLine(e.Message);
            }

            Console.Error.WriteLine("Not saved, nothing was changed.");
            return 1;
        }

        return WithService(a, root, (_, service) =>
        {
            var result = service.SaveProfile(input);
            Print(result.Profile, result.Warnings);
            Console.WriteLine(
                $"profile saved; unreviewed documents decided again: {result.Redecided.Count}"
                    + (
                        result.Redecided.Count > 0
                            ? $" ({string.Join(", ", result.Redecided)})"
                            : ""
                    )
            );
            return 0;
        });
    }

    private static void Print(UserProfile profile, IReadOnlyList<ProfileWarning> warnings)
    {
        foreach (var field in ProfileFields.Values)
        {
            Console.WriteLine($"{field}: {string.Join(" | ", ProfileFields.Of(profile, field))}");
        }

        foreach (var w in warnings)
        {
            Console.WriteLine($"warning: {w.Message}");
        }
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

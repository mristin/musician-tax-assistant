using System.Reflection;
using System.Text.Json.Nodes;
using MusicianTax.Archive;
using MusicianTax.Dataset;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax</c> command line (DESIGN.md §6.15).</summary>
public static class Program
{
    private const string Usage = """
        Usage:
          mtax --version                       print the version and where the models are
          mtax synth generate --config <file.json> [--seed <n>] --out <dir> [--threads <n>]
          mtax synth validate <dir>            exit code 1 if a hard gate fails
          mtax synth report <dir>              statistics, contact sheets and overlay pages
          mtax synth fixtures --out <dir>      regenerate the checked-in fixture set
          mtax synth compare <a> <b> [--json-only]
                                               compare two generated datasets byte for byte
          mtax ingest file <file> [--out <file.json>] [--no-ocr] [--models <dir>] [OCR options]
                                               ingest one PDF or XML file
          mtax ingest pages <dataset> --out <dir> [--split <s>[,<s>…]] [--dpi <n>]
                                               export the pages that need OCR as PNG (for external engines)
          mtax ingest eval <dataset> [--split <s>[,<s>…]] [--engine paddle|text]
                           [--predictions <dir> --engine <label>] [--save-predictions <dir>] [--kind <k>[,<k>…]] [--threads <n>] [--limit <n>]
                                               score ingestion against the annotations
          mtax ingest batch <dataset> --out <dir> [--split <s>[,<s>…]] [--threads <n>] [--no-ocr]
                                               ingest every document into <dir>/<doc_id>.json (resumable)
          OCR options: --dpi <n> --det-max-side <n> --word-height <f> --unclip <f> --box-threshold <f>
          mtax features export <dataset> --ingested <dir> --out <dir>
                                               vocabulary from train; TF-IDF, dense features and labels per split
          mtax classify file <file.pdf|file.xml|ingested.json> [--profile <profile.json>] [--model <dir>] [--linear] [--out <file.json>]
                                               classify one document (OCR options apply to PDFs)
          mtax classify eval <dataset> --ingested <dir> [--split <s>[,<s>…]] [--model <dir>] [--linear] [--label <l>] [--threads <n>] [--skip-missing]
                                               score the classifier against the dataset's labels
          mtax classify check --features <dir> --expected <file.npy> [--split <s>] [--model <dir>]
                                               equivalence test: C# scores against the training script's
          mtax extract export <dataset> --ingested <dir> --out <dir> [--classifier <dir>]
                                               word graphs, features and labels per split for training
          mtax extract file <file.pdf|file.xml|ingested.json> [--profile <profile.json>] [--model <dir>] [--rules] [--out <file.json>]
                                               extract the fields of one document
          mtax extract eval <dataset> --ingested <dir> [--split <s>[,<s>…]] [--model <dir>] [--rules] [--label <l>] [--threads <n>] [--skip-missing]
                                               score extracted fields against the annotations
          mtax extract check --features <dir> --expected <file.npy> [--expected-edges <file.npy>] [--split <s>] [--model <dir>]
                                               equivalence test: C# tagger outputs against the training script's
          mtax check file <file.pdf|file.xml|ingested.json> [--profile <profile.json>] [--model <dir>] [--out <file.json>]
                                               check the amounts and dates of one document
          mtax check eval <dataset> --ingested <dir> [--split <s>[,<s>…]] [--model <dir>] [--label <l>] [--threads <n>]
                                               score the checks against the annotations
          mtax template fingerprint <ingested.json>
                                               print the layout fingerprint of a document
          mtax template eval <dataset> --ingested <dir> [--split <s>[,<s>…]] [--threshold <t>] [--model <dir>] [--label <l>]
                                               score template discovery and transfer
          mtax reconcile train <dataset> --out <dir> [--thresholds <evidence>,<lines>,<payment>] [--exclude-family <f>[,<f>…]]
                                               fit the pair models on the train annotations
          mtax reconcile eval <dataset> [--ingested <dir>] [--split <s>[,<s>…]] [--model <dir>] [--label <l>] [--details <jsonl>] [--worlds-with-family <f>] [--without-references]
                                               score grouping, duplicates and payment matching
          mtax calibrate fit <dataset> --ingested <dir> [--out <dir>]
                                               fit conformal sets and field calibration on the calibration split
          mtax calibrate eval <dataset> --ingested <dir> [--split <s>[,<s>…]] [--model <dir>] [--label <l>]
                                               score coverage, calibration and review priority
          mtax archive init <dir>              create an archive (SQLite store and folders)
          mtax archive add <dir> <file>…       read, classify, extract, check and store files
          mtax archive list <dir> [--by-risk]  list documents (riskiest unreviewed first)
          mtax archive show <dir> <id>         print a document's fields (JSON)
          mtax archive correct <dir> <id> [--set <field>=<value>]… [--business-share <percent>]
                                               correct header fields, mark reviewed, learn the template;
                                               the business share (0–100, empty clears) of an expense used
                                               privately too: only that share counts in the tax draft
          mtax archive lines <dir> <id> [--edit <n>:<column>=<value>]… [--add <column>=<value>[;…]]… [--delete <n>]…
                                               list line items and their doubts, or correct them (columns: description,
                                               quantity, unit_price, vat_rate, line_total, purpose; empty value clears)
          mtax archive set-class <dir> <id> <class>
                                               set the class (e.g. of a document flagged out of scope), extract again
          mtax archive export <dir> <file.csv|file.xlsx>
          mtax archive backup <dir> <file.zip>
          mtax archive restore <file.zip> <new or empty dir> [--replace]
                                               verify a backup, then restore it; --replace takes the place
                                               of an archive, which is kept as <dir>.before-restore-<time>
          mtax archive profile <dir> [--name <n>]… [--iban <i>]… [--vat-id <v>]… [--tax-number <t>]…
                                               print the user profile, or replace the lists given (an empty
                                               value empties one), check and save it, decide unreviewed
                                               documents again
          mtax archive audit <dir>             print the audit log
          mtax tax draft <archive> [--mapping <file>] [--include-unreviewed] [--reconcile] [--rates <rates.json>] [--out <draft.json>]
                                               a tax draft (never for filing as it stands)
          mtax tax eval <dataset> --ingested <dir> [--split <s>[,<s>…]] [--label <l>] [--details <file.jsonl>]
                                               drafts from the pipeline against drafts from the annotations
          mtax fx fetch --out <rates.json> [--period today|90d|all]
                                               download ECB reference rates (the only network access)
          mtax fx show <rates.json> --currency <ISO> --date <yyyy-mm-dd> [--amount <n>]
          mtax schema export --out <dir>       write the JSON schemas
        """;

    public static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (UsageException e)
        {
            Console.Error.WriteLine(e.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
    }

    private static int Run(string[] args)
    {
        if (args.Length == 1 && args[0] == "--version")
        {
            return PrintVersion();
        }

        if (args.Length >= 2 && args[0] == "synth")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "generate" => Generate(rest),
                "validate" => Validate(rest),
                "report" => Report(rest),
                "fixtures" => Fixtures(rest),
                "compare" => Compare(rest),
                _ => throw new UsageException($"Unknown command: synth {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "ingest")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "file" => IngestCommands.File(rest),
                "eval" => IngestCommands.Eval(rest),
                "pages" => IngestCommands.Pages(rest),
                "batch" => IngestCommands.Batch(rest),
                _ => throw new UsageException($"Unknown command: ingest {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "classify")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "file" => ClassifyCommands.File(rest),
                "eval" => ClassifyCommands.Eval(rest),
                "check" => ClassifyCommands.Check(rest),
                _ => throw new UsageException($"Unknown command: classify {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "tax")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "draft" => TaxCommands.Draft(rest),
                "eval" => TaxCommands.Eval(rest),
                _ => throw new UsageException($"Unknown command: tax {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "archive")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "init" => ArchiveCommands.Init(rest),
                "add" => ArchiveCommands.Add(rest),
                "list" => ArchiveCommands.List(rest),
                "show" => ArchiveCommands.Show(rest),
                "correct" => ArchiveCommands.Correct(rest),
                "lines" => ArchiveCommands.Lines(rest),
                "set-class" => ArchiveCommands.SetClass(rest),
                "export" => ArchiveCommands.Export(rest),
                "backup" => ArchiveCommands.Backup(rest),
                "restore" => ArchiveCommands.Restore(rest),
                "profile" => ArchiveCommands.Profile(rest),
                "audit" => ArchiveCommands.Audit(rest),
                _ => throw new UsageException($"Unknown command: archive {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "fx")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "fetch" => FxCommands.Fetch(rest),
                "show" => FxCommands.Show(rest),
                _ => throw new UsageException($"Unknown command: fx {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "calibrate")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "fit" => CalibrateCommands.Fit(rest),
                "eval" => CalibrateCommands.Eval(rest),
                _ => throw new UsageException($"Unknown command: calibrate {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "reconcile")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "train" => ReconcileCommands.Train(rest),
                "eval" => ReconcileCommands.Eval(rest),
                _ => throw new UsageException($"Unknown command: reconcile {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "template")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "fingerprint" => TemplateCommands.Fingerprint(rest),
                "eval" => TemplateCommands.Eval(rest),
                _ => throw new UsageException($"Unknown command: template {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "check")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "file" => CheckCommands.File(rest),
                "eval" => CheckCommands.Eval(rest),
                _ => throw new UsageException($"Unknown command: check {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "extract")
        {
            var rest = new Args(args[2..]);
            return args[1] switch
            {
                "export" => ExtractCommands.Export(rest),
                "file" => ExtractCommands.File(rest),
                "eval" => ExtractCommands.Eval(rest),
                "check" => ExtractCommands.Check(rest),
                _ => throw new UsageException($"Unknown command: extract {args[1]}"),
            };
        }

        if (args.Length >= 2 && args[0] == "features" && args[1] == "export")
        {
            var rest = new Args(args[2..]);
            var manifest = Features.FeatureExport.Run(
                rest.Positional(0),
                rest.Required("--ingested"),
                rest.Required("--out"),
                msg => Console.Error.WriteLine(msg)
            );
            Console.WriteLine(
                $"{manifest.Documents.Values.Sum()} documents, text dimension {manifest.TextDimension}, {manifest.DenseNames.Count} dense features, {manifest.Missing.Count} without an ingested record → {rest.Required("--out")}"
            );
            return manifest.Missing.Count == 0 ? 0 : 1;
        }

        if (args.Length >= 2 && args[0] == "schema" && args[1] == "export")
        {
            var rest = new Args(args[2..]);
            var outDir = rest.Required("--out");
            foreach (var (fileName, type) in SchemaExport.TopLevel)
            {
                AtomicFile.Write(
                    Path.Combine(outDir, fileName),
                    System.Text.Encoding.UTF8.GetBytes(SchemaExport.Export(type))
                );
            }

            return 0;
        }

        Console.Error.WriteLine(Usage);
        return args.Length == 0 || args[0] is "-h" or "--help" ? 0 : 2;
    }

    private static int Generate(Args a)
    {
        var configPath = a.Required("--config");
        var outDir = a.Required("--out");
        var node = JsonNode.Parse(File.ReadAllText(configPath))!;
        if (a.Optional("--seed") is { } seed)
        {
            node["seed"] = ulong.Parse(seed, System.Globalization.CultureInfo.InvariantCulture);
        }

        var threads = a.Optional("--threads") is { } t
            ? int.Parse(t, System.Globalization.CultureInfo.InvariantCulture)
            : (int?)null;
        return GenerateFrom(node, outDir, threads);
    }

    private static int GenerateFrom(JsonNode node, string outDir, int? threads)
    {
        var config = System.Text.Json.JsonSerializer.Deserialize<SynthesisConfig>(
            node,
            Json.Indented
        ) ?? throw new UsageException("Empty configuration.");
        var result = DatasetGenerator.Generate(config, node, outDir, threads, msg =>
        {
            lock (Console.Error)
            {
                Console.Error.Write("\r" + msg + "   ");
            }
        });
        Console.Error.WriteLine();
        Console.WriteLine(
            $"{result.Manifest.DocumentCount} documents ({result.PageCount} pages) in {result.Manifest.WorldCount} worlds, {result.Elapsed.TotalSeconds:F1} s → {outDir}"
        );
        foreach (var (split, n) in result.Manifest.DocumentsPerSplit)
        {
            Console.WriteLine($"  {split, -22} {n, 6}");
        }

        if (result.Problems.Count > 0)
        {
            Console.WriteLine(
                $"{result.Problems.Count} problems during generation (see reports/generation.json); first: {result.Problems[0]}"
            );
        }

        return 0;
    }

    private static int Validate(Args a)
    {
        var dir = a.Positional(0);
        var gates = DatasetValidator.Validate(dir, name =>
            Console.Error.WriteLine($"gate {name} …")
        );
        DatasetReport.WriteQuality(dir, gates);
        foreach (var g in gates)
        {
            Console.WriteLine(
                $"{g.Status, -8} {g.Name, -22} checked {g.Checked, 6}, problems {g.Problems.Count}{(g.Note is null ? "" : "  (" + g.Note + ")")}"
            );
            foreach (var p in g.Problems.Take(5))
            {
                Console.WriteLine($"           {p}");
            }
        }

        var failed = gates.Count(g => g.Status == GateResult.Fail);
        Console.WriteLine(failed == 0 ? "All hard gates pass." : $"{failed} gate(s) failed.");
        return failed == 0 ? 0 : 1;
    }

    private static int Report(Args a)
    {
        var dir = a.Positional(0);
        DatasetReport.Write(dir);
        Console.WriteLine($"Wrote {Path.Combine(dir, "reports", "report.md")}");
        return 0;
    }

    private static int Fixtures(Args a)
    {
        var outDir = a.Required("--out");
        var configPath = a.Optional("--config")
            ?? Path.Combine(FindRoot(), "configs", "synthesis", "fixture.json");
        var node = JsonNode.Parse(File.ReadAllText(configPath))!;
        var code = GenerateFrom(
            node,
            outDir,
            a.Optional("--threads") is { } t
                ? int.Parse(t, System.Globalization.CultureInfo.InvariantCulture)
                : null
        );
        // The run report holds timing and the commit, which differ between runs: not part of the fixture.
        File.Delete(Path.Combine(outDir, "reports", "run.json"));
        return code;
    }

    private static int Compare(Args a)
    {
        var left = a.Positional(0);
        var right = a.Positional(1);
        var jsonOnly = a.Flag("--json-only");
        var differences = DatasetComparer.Compare(left, right, jsonOnly);
        foreach (var d in differences)
        {
            Console.WriteLine(d);
        }

        Console.WriteLine(
            differences.Count == 0 ? "Identical." : $"{differences.Count} difference(s)."
        );
        return differences.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// The version and the models directory, also the smoke test of a package (dev/publish.py):
    /// no models is an error.
    /// </summary>
    private static int PrintVersion()
    {
        var version = typeof(Program)
            .Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            ?? "unknown";
        Console.WriteLine($"mtax {version}");
        Console.WriteLine($"models: {ModelsDir()}");
        return 0;
    }

    /// <summary>
    /// The default models directory: next to the executable in a package (in a macOS bundle
    /// under <c>Contents/Resources</c>), else the repository's <c>models/</c> above the
    /// executable or the working directory.
    /// </summary>
    internal static string ModelsDir() =>
        ModelPaths.FindModelsDir(ModelPaths.ApplicationSearchDirs(Directory.GetCurrentDirectory()))
        ?? throw new UsageException(
            "No models found next to mtax or in a checkout of the repository; pass the model options."
        );

    internal static string FindRoot()
    {
        for (
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            dir is not null;
            dir = dir.Parent
        )
        {
            if (File.Exists(Path.Combine(dir.FullName, "MusicianTax.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new UsageException("Run inside the repository or pass --config.");
    }
}

/// <summary>A wrong command line.</summary>
public sealed class UsageException(string message) : Exception(message);

/// <summary>A minimal argument parser: <c>--key value</c>, flags and positionals.</summary>
internal sealed class Args
{
    private readonly Dictionary<string, string> _options = new(StringComparer.Ordinal);
    private readonly HashSet<string> _flags = new(StringComparer.Ordinal);
    private readonly List<string> _positionals = [];
    private readonly List<(string Key, string Value)> _all = [];

    public Args(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                if (
                    i + 1 < args.Length
                    && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
                    && args[i]
                        is not (
                            "--json-only"
                            or "--no-ocr"
                            or "--linear"
                            or "--skip-missing"
                            or "--rules"
                            or "--by-risk"
                            or "--include-unreviewed"
                            or "--reconcile"
                            or "--replace"
                        )
                )
                {
                    _options[args[i]] = args[i + 1];
                    _all.Add((args[i], args[++i]));
                }
                else
                {
                    _flags.Add(args[i]);
                }
            }
            else
            {
                _positionals.Add(args[i]);
            }
        }
    }

    public string Required(string key) =>
        _options.TryGetValue(key, out var v) ? v : throw new UsageException($"Missing {key}.");

    public string? Optional(string key) => _options.GetValueOrDefault(key);

    public bool Flag(string key) => _flags.Contains(key);

    /// <summary>Every value of an option given more than once, in order.</summary>
    public IReadOnlyList<string> All(string key) =>
        [.. _all.Where(o => o.Key == key).Select(o => o.Value)];

    public int PositionalCount => _positionals.Count;

    public string Positional(int i) =>
        i < _positionals.Count ? _positionals[i] : throw new UsageException("Missing argument.");
}

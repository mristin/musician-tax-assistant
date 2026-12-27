using System.Text.Json.Nodes;
using MusicianTax.Dataset;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Cli;

/// <summary>The <c>mtax</c> command line (DESIGN.md §6.15).</summary>
public static class Program
{
    private const string Usage = """
        Usage:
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
          OCR options: --dpi <n> --det-max-side <n> --word-height <f> --unclip <f> --box-threshold <f>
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
                _ => throw new UsageException($"Unknown command: ingest {args[1]}"),
            };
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

    public Args(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                if (
                    i + 1 < args.Length
                    && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
                    && args[i] is not ("--json-only" or "--no-ocr")
                )
                {
                    _options[args[i]] = args[++i];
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

    public string Positional(int i) =>
        i < _positionals.Count ? _positionals[i] : throw new UsageException("Missing argument.");
}

using System.Text.Json.Nodes;
using MusicianTax.Dataset;
using MusicianTax.Ingestion.Pdf;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.IntegrationTests;

/// <summary>
/// Regenerates the checked-in fixture set (DESIGN.md §6.11) and compares it: JSON and XML
/// byte for byte on every platform, binaries byte for byte on Linux, which produced the
/// checked-in copy. Only the pixels of simulated scans may differ slightly: Skia warps and
/// blurs with the vector instructions of the CPU, which round differently. Set MTAX_UPDATE_SNAPSHOTS=1 to refresh it after an intended change
/// (or run <c>mtax synth fixtures --out tests/fixtures/synthetic</c>).
/// </summary>
public sealed class FixtureTests : IClassFixture<FixtureTests.Generated>
{
    private readonly Generated _generated;

    public FixtureTests(Generated generated) => _generated = generated;

    [Fact]
    public void Regenerated_fixture_equals_the_checked_in_one()
    {
        var checkedIn = Path.Combine(Root, "tests", "fixtures", "synthetic");
        if (Environment.GetEnvironmentVariable("MTAX_UPDATE_SNAPSHOTS") == "1")
        {
            Directory.Delete(checkedIn, recursive: true);
            CopyDirectory(_generated.Dir, checkedIn);
        }

        foreach (
            var pdf in Directory
                .EnumerateFiles(checkedIn, "*.pdf", SearchOption.AllDirectories)
                .Take(1)
        )
        {
            Assert.False(
                File.ReadAllText(pdf)
                    .StartsWith("version https://git-lfs", StringComparison.Ordinal),
                "The fixture PDFs are Git LFS pointers. Run `git lfs install && git lfs pull`."
            );
        }

        var differences = DatasetComparer.Compare(checkedIn, _generated.Dir, jsonOnly: true);
        if (OperatingSystem.IsLinux())
        {
            differences.AddRange(CompareBinaries(checkedIn, _generated.Dir));
        }

        Assert.True(differences.Count == 0, string.Join("\n", differences.Take(30)));
    }

    [Fact]
    public void Generating_twice_gives_identical_bytes()
    {
        var again = Path.Combine(Path.GetTempPath(), "mtax-fixture-" + Path.GetRandomFileName());
        try
        {
            Generated.Run(again, parallelism: 1);
            var differences = DatasetComparer.Compare(_generated.Dir, again, jsonOnly: false);
            Assert.True(differences.Count == 0, string.Join("\n", differences.Take(30)));
        }
        finally
        {
            Directory.Delete(again, recursive: true);
        }
    }

    [Fact]
    public void Fixture_passes_every_hard_gate()
    {
        var gates = DatasetValidator.Validate(_generated.Dir);
        var failed = gates.Where(g => g.Status == GateResult.Fail).ToList();
        Assert.True(
            failed.Count == 0,
            string.Join(
                "\n",
                failed.Select(g => $"{g.Name}: {string.Join("; ", g.Problems.Take(5))}")
            )
        );
    }

    [Fact]
    public void Fixture_covers_every_class_kind_and_severity()
    {
        var docs = Json.ReadJsonLines<DocumentRecord>(
            Path.Combine(_generated.Dir, "documents.jsonl")
        );
        Assert.Equal(
            Enum.GetValues<DocumentClass>().Order(),
            docs.Select(d => d.Class).Distinct().Order()
        );
        Assert.Equal(
            Enum.GetValues<DocumentKind>().Order(),
            docs.Select(d => d.Kind).Distinct().Order()
        );
        Assert.Equal(
            Enum.GetValues<SeverityTier>().Order(),
            docs.Select(d => d.Degradation?.Severity ?? SeverityTier.None).Distinct().Order()
        );
        Assert.Contains(docs, d => d.Language == "en");
        Assert.InRange(docs.Count, 20, 40);
    }

    [Fact]
    public void Validator_catches_a_tampered_annotation()
    {
        var copy = Path.Combine(Path.GetTempPath(), "mtax-tampered-" + Path.GetRandomFileName());
        try
        {
            CopyDirectory(_generated.Dir, copy);
            // The first native document with a value token (out-of-scope documents have none).
            var (path, node, token) = Json.ReadJsonLines<DocumentRecord>(
                    Path.Combine(copy, "documents.jsonl")
                )
                .Where(d => d.Kind == DocumentKind.Native)
                .Select(d =>
                {
                    var p = Path.Combine(copy, "annotations", d.Id + ".json");
                    var n = JsonNode.Parse(File.ReadAllText(p))!;
                    var t = n["tokens"]!
                        .AsArray()
                        .FirstOrDefault(t => t!["role"]!.GetValue<string>() == "value");
                    return (p, n, t);
                })
                .First(x => x.t is not null);
            token!["box"]!["x0"] = token["box"]!["x0"]!.GetValue<double>() + 0.05;
            File.WriteAllBytes(path, Json.ToBytes(node));
            var gates = DatasetValidator.Validate(copy);
            Assert.Equal(
                GateResult.Fail,
                gates.Single(g => g.Name == "token_pdf_agreement").Status
            );
        }
        finally
        {
            Directory.Delete(copy, recursive: true);
        }
    }

    /// <summary>
    /// The differences between the PDFs: of the bytes, or of the pixels for simulated scans.
    /// </summary>
    private static IEnumerable<string> CompareBinaries(string left, string right)
    {
        var scans = Json.ReadJsonLines<DocumentRecord>(Path.Combine(left, "documents.jsonl"))
            .Where(d => d.Degradation is { Severity: not SeverityTier.None })
            .Select(d => $"differs: {d.File}")
            .ToHashSet(StringComparer.Ordinal);
        foreach (var difference in DatasetComparer.Compare(left, right, jsonOnly: false))
        {
            if (difference == "differs: documents.jsonl")
            {
                // Only the SHA-256 of the PDFs: the rest is compared with jsonOnly.
                continue;
            }

            if (!scans.Contains(difference))
            {
                yield return difference;
                continue;
            }

            var file = difference["differs: ".Length..];
            var error = PixelDifference(Path.Combine(left, file), Path.Combine(right, file));
            if (error > MaxPixelDifference)
            {
                yield return $"{difference} (mean pixel difference {error:F3})";
            }
        }
    }

    /// <summary>The largest mean absolute difference over the pages, in levels of 0 to 255.</summary>
    private static double PixelDifference(string left, string right)
    {
        using var a = PdfiumRenderer.Open(File.ReadAllBytes(left));
        using var b = PdfiumRenderer.Open(File.ReadAllBytes(right));
        if (a.PageCount != b.PageCount)
        {
            return double.PositiveInfinity;
        }

        var worst = 0.0;
        for (var page = 1; page <= a.PageCount; page++)
        {
            if (a.PageSize(page) != b.PageSize(page))
            {
                return double.PositiveInfinity;
            }

            var (w, h) = a.PageSize(page);
            var (pw, ph) = ((int)Math.Round(w * 2), (int)Math.Round(h * 2));
            var x = a.Render(page, pw, ph).Bgra;
            var y = b.Render(page, pw, ph).Bgra;
            worst = Math.Max(worst, x.Zip(y, (p, q) => (double)Math.Abs(p - q)).Average());
        }

        return worst;
    }

    /// <summary>
    /// Room for rounding only, in levels of 0 to 255 (geometry and parameters are in the JSON).
    /// </summary>
    private const double MaxPixelDifference = 0.25;

    private static string Root { get; } = FindRoot();

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "MusicianTax.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static void CopyDirectory(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>The fixture, generated once per test class into a temporary directory.</summary>
    public sealed class Generated : IDisposable
    {
        public Generated()
        {
            Dir = Path.Combine(Path.GetTempPath(), "mtax-fixture-" + Path.GetRandomFileName());
            Run(Dir, parallelism: null);
        }

        public string Dir { get; }

        public static void Run(string dir, int? parallelism)
        {
            var configPath = Path.Combine(Root, "configs", "synthesis", "fixture.json");
            var node = JsonNode.Parse(File.ReadAllText(configPath))!;
            var config = System.Text.Json.JsonSerializer.Deserialize<SynthesisConfig>(
                node,
                Json.Indented
            )!;
            DatasetGenerator.Generate(config, node, dir, parallelism);
            File.Delete(Path.Combine(dir, "reports", "run.json"));
        }

        public void Dispose() => Directory.Delete(Dir, recursive: true);
    }
}

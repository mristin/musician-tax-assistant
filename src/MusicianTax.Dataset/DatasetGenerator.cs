using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Rendering;
using MusicianTax.Schema;
using MusicianTax.Synthesis;
using SkiaSharp;

namespace MusicianTax.Dataset;

/// <summary>The planned worlds of a dataset (cheap: no rendering).</summary>
public sealed record DatasetPlan(
    SynthesisConfig Config,
    SupplierPool Pool,
    IReadOnlyList<World> Worlds
);

/// <summary>The outcome of generating a dataset.</summary>
public sealed record GenerationResult(
    DatasetManifest Manifest,
    IReadOnlyList<string> Problems,
    TimeSpan Elapsed,
    int PageCount
);

/// <summary>
/// Plans worlds until every split reaches its document target, renders them in parallel and
/// writes the dataset (DESIGN.md §6.11). All files except <c>reports/run.json</c> depend only
/// on the configuration, so they are byte-identical between runs.
/// </summary>
public static class DatasetGenerator
{
    /// <summary>The order in which splits get world indices (fixed, so plans are stable).</summary>
    public static readonly IReadOnlyList<string> SplitOrder = Splits.All;

    public static DatasetPlan Plan(SynthesisConfig config, Action<string>? progress = null)
    {
        var pool = SupplierPool.Build(config);
        var generator = new WorldGenerator(config, pool);
        var worlds = new List<World>();
        var index = 0;
        foreach (var split in SplitOrder)
        {
            if (!config.SplitDocumentTargets.TryGetValue(split, out var target) || target <= 0)
            {
                continue;
            }

            var count = 0;
            while (count < target)
            {
                progress?.Invoke($"planning world {index} ({split})");
                var world = generator.Generate(index++, split);
                worlds.Add(world);
                count += world.DocumentCount;
            }
        }

        // Variety worlds come last, so every other world keeps its index (D36).
        var variety = 0;
        while (variety < config.VarietyTrainDocuments)
        {
            progress?.Invoke($"planning world {index} (train, variety)");
            var world = generator.Generate(index++, Splits.Train, variety: true);
            worlds.Add(world);
            variety += world.DocumentCount;
        }

        // Unknown-only calibration worlds in the tuning kinds come after them (D41).
        var tuning = 0;
        while (tuning < config.CalibrationUnknownDocuments)
        {
            progress?.Invoke($"planning world {index} (calibration, unknown)");
            var world = generator.Generate(index++, Splits.Calibration, tuningUnknown: true);
            worlds.Add(world);
            tuning += world.DocumentCount;
        }

        return new DatasetPlan(config, pool, worlds);
    }

    /// <summary>Generate the dataset into <paramref name="outDir"/> (created or overwritten).</summary>
    public static GenerationResult Generate(
        SynthesisConfig config,
        JsonNode configJson,
        string outDir,
        int? parallelism = null,
        Action<string>? progress = null
    )
    {
        var watch = Stopwatch.StartNew();
        var plan = Plan(config, progress);
        Directory.CreateDirectory(outDir);
        foreach (var sub in new[] { "annotations", "pdf", "xml", "pages" })
        {
            var dir = Path.Combine(outDir, sub);
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        var records = new ConcurrentBag<DocumentRecord>();
        var problems = new ConcurrentBag<string>();
        var pages = 0;
        var done = 0;
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = parallelism ?? Environment.ProcessorCount,
        };
        Parallel.ForEach(
            plan.Worlds,
            options,
            () => new Worker(config),
            (world, _, worker) =>
            {
                foreach (
                    var (record, pageCount, worldProblems) in worker.RenderWorld(world, outDir)
                )
                {
                    records.Add(record);
                    Interlocked.Add(ref pages, pageCount);
                    foreach (var p in worldProblems)
                    {
                        problems.Add(p);
                    }
                }

                var n = Interlocked.Increment(ref done);
                progress?.Invoke($"world {n}/{plan.Worlds.Count}");
                return worker;
            },
            worker => worker.Dispose()
        );

        var sorted = records.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
        var manifest = WriteTables(plan, sorted, configJson, outDir);
        var problemList = problems.Order(StringComparer.Ordinal).ToList();
        watch.Stop();
        var run = new JsonObject
        {
            ["generator_version"] = SynthesisConfig.GeneratorVersion,
            ["git_commit"] = GitInfo.Commit(Directory.GetCurrentDirectory()),
            ["elapsed_seconds"] = Math.Round(watch.Elapsed.TotalSeconds, 2),
            ["documents"] = sorted.Count,
            ["pages"] = pages,
            ["documents_per_second"] = Math.Round(
                sorted.Count / Math.Max(0.001, watch.Elapsed.TotalSeconds),
                2
            ),
            ["pages_per_second"] = Math.Round(
                pages / Math.Max(0.001, watch.Elapsed.TotalSeconds),
                2
            ),
            ["parallelism"] = options.MaxDegreeOfParallelism,
        };
        // Deterministic, unlike run.json: kept in the fixture and read by the validator.
        AtomicFile.Write(
            Path.Combine(outDir, "reports", "generation.json"),
            Json.ToBytes(
                new JsonObject
                {
                    ["problems"] = new JsonArray([.. problemList.Select(p => (JsonNode)p)]),
                }
            )
        );
        AtomicFile.Write(Path.Combine(outDir, "reports", "run.json"), Json.ToBytes(run));
        return new GenerationResult(manifest, problemList, watch.Elapsed, pages);
    }

    private static DatasetManifest WriteTables(
        DatasetPlan plan,
        List<DocumentRecord> records,
        JsonNode configJson,
        string outDir
    )
    {
        var parties = new Dictionary<string, Party>(StringComparer.Ordinal);
        foreach (
            var p in plan.Pool.Suppliers.Concat(
                plan.Worlds.SelectMany(w => w.Parties.Append(w.Musician))
            )
        )
        {
            parties.TryAdd(p.Id, p);
        }

        AtomicFile.Write(
            Path.Combine(outDir, "parties.jsonl"),
            Json.ToJsonLines(parties.Values.OrderBy(p => p.Id, StringComparer.Ordinal))
        );
        AtomicFile.Write(
            Path.Combine(outDir, "transactions.jsonl"),
            Json.ToJsonLines(
                plan.Worlds.SelectMany(w => w.Transactions)
                    .OrderBy(t => t.Id, StringComparer.Ordinal)
            )
        );
        AtomicFile.Write(
            Path.Combine(outDir, "payments.jsonl"),
            Json.ToJsonLines(
                plan.Worlds.SelectMany(w => w.Payments).OrderBy(p => p.Id, StringComparer.Ordinal)
            )
        );
        AtomicFile.Write(
            Path.Combine(outDir, "exchange_rates.json"),
            Json.ToBytes(SyntheticRates.For(plan.Config.Seed, plan.Config.TaxYear))
        );
        AtomicFile.Write(Path.Combine(outDir, "documents.jsonl"), Json.ToJsonLines(records));
        var splits = plan
            .Worlds.OrderBy(w => w.Id, StringComparer.Ordinal)
            .Select(w => new SplitRecord("world", w.Id, w.Split))
            .Concat(records.Select(r => new SplitRecord("document", r.Id, r.Split)));
        AtomicFile.Write(Path.Combine(outDir, "splits.jsonl"), Json.ToJsonLines(splits));
        var worldsAsJson = new JsonArray([
            .. plan
                .Worlds.OrderBy(w => w.Id, StringComparer.Ordinal)
                .Select(w =>
                    (JsonNode)
                        new JsonObject
                        {
                            ["id"] = w.Id,
                            ["index"] = w.Index,
                            ["split"] = w.Split,
                            ["musician_id"] = w.Musician.Id,
                            ["unknown_only"] = w.UnknownOnly,
                        }
                ),
        ]);
        AtomicFile.Write(Path.Combine(outDir, "worlds.json"), Json.ToBytes(worldsAsJson));

        var configBytes = Json.ToBytes(configJson);
        var manifest = new DatasetManifest
        {
            Name = plan.Config.Name,
            GeneratorVersion = SynthesisConfig.GeneratorVersion,
            Seed = plan.Config.Seed,
            ConfigSha256 = Sha256Hex.Of(configBytes),
            Config = configJson.DeepClone(),
            WorldCount = plan.Worlds.Count,
            DocumentCount = records.Count,
            DocumentsPerSplit = Counts(records.Select(r => r.Split)),
            DocumentsPerClass = Counts(
                records.Select(r => JsonNamingPolicy.SnakeCaseLower.ConvertName(r.Class.ToString()))
            ),
            HeldOutSuppliers =
            [
                .. plan.Pool.HeldOut.Select(s => s.Id).Order(StringComparer.Ordinal),
            ],
            HeldOutFamilies = [.. plan.Pool.HeldOutFamilies.Order(StringComparer.Ordinal)],
            ValidationFamilies = [.. plan.Pool.ValidationFamilies.Order(StringComparer.Ordinal)],
        };
        AtomicFile.Write(Path.Combine(outDir, "dataset.json"), Json.ToBytes(manifest));
        return manifest;
    }

    private static SortedDictionary<string, int> Counts(IEnumerable<string> keys)
    {
        var d = new SortedDictionary<string, int>(StringComparer.Ordinal);
        foreach (var k in keys)
        {
            d[k] = d.GetValueOrDefault(k) + 1;
        }

        return d;
    }

    /// <summary>Per-thread rendering state (Skia fonts are not shared across threads).</summary>
    private sealed class Worker : IDisposable
    {
        private readonly SynthesisConfig _config;
        private readonly FontRegistry _fonts;
        private readonly DocumentRenderer _renderer;
        private readonly VariantRenderer _variants;

        public Worker(SynthesisConfig config)
        {
            _config = config;
            _fonts = new FontRegistry(FontRegistry.DefaultDirectory());
            _renderer = new DocumentRenderer(_fonts, config.Seed);
            _variants = new VariantRenderer(_renderer, config.Seed, config.Dpi);
        }

        public void Dispose() => _fonts.Dispose();

        public IEnumerable<(
            DocumentRecord Record,
            int Pages,
            IReadOnlyList<string> Problems
        )> RenderWorld(World world, string outDir)
        {
            var rendered = new Dictionary<string, RenderedDocument>(StringComparer.Ordinal);
            foreach (var spec in world.Documents)
            {
                var problems = new List<string>();
                if (spec.Xml == XmlMode.XmlOnly)
                {
                    var xml = CiiXml.Write(spec);
                    var annotation = AnnotationBuilder.BuildXml(
                        spec,
                        spec.Id,
                        CiiXml.VisibleValues(spec)
                    );
                    WriteFile(outDir, $"xml/{spec.Id}.xml", xml);
                    WriteFile(outDir, $"annotations/{spec.Id}.json", Json.ToBytes(annotation));
                    yield return (
                        Record(
                            spec,
                            spec.Id,
                            null,
                            null,
                            DocumentKind.Xml,
                            0,
                            $"xml/{spec.Id}.xml",
                            xml,
                            world.Id,
                            $"xml/{spec.Id}.xml"
                        ),
                        0,
                        problems
                    );
                    continue;
                }

                var doc = _renderer.Render(spec);
                rendered[spec.Id] = doc;
                problems.AddRange(PdfVerifier.Verify(doc.Pdf, doc.Annotation));
                var pdf = doc.Pdf;
                string? xmlFile = null;
                if (spec.Xml == XmlMode.Hybrid)
                {
                    var xml = CiiXml.Write(spec);
                    xmlFile = $"xml/{spec.Id}.xml";
                    WriteFile(outDir, xmlFile, xml);
                    pdf = HybridPdf.Embed(pdf, xml);
                }

                WriteFile(outDir, $"pdf/{spec.Id}.pdf", pdf);
                WriteFile(outDir, $"annotations/{spec.Id}.json", Json.ToBytes(doc.Annotation));
                if (_config.WritePagePngs)
                {
                    for (var p = 1; p <= doc.Layout.Pages.Count; p++)
                    {
                        using var bmp = _renderer.Skia.RenderRaster(doc.Layout, p, _config.Dpi);
                        WriteFile(outDir, $"pages/{spec.Id}/p{p:000}.png", Png(bmp));
                    }
                }

                var kind = spec.Xml == XmlMode.Hybrid ? DocumentKind.Xml : DocumentKind.Native;
                yield return (
                    Record(
                        spec,
                        spec.Id,
                        null,
                        null,
                        kind,
                        doc.Layout.Pages.Count,
                        $"pdf/{spec.Id}.pdf",
                        pdf,
                        world.Id,
                        xmlFile
                    ),
                    doc.Layout.Pages.Count,
                    problems
                );
            }

            foreach (var v in world.Variants)
            {
                var parent = rendered[v.ParentId];
                var variant = _variants.Render(parent, v);
                var problems = new List<string>(variant.InkProblems);
                if (variant.Kind == DocumentKind.Mixed)
                {
                    problems.AddRange(PdfVerifier.Verify(variant.Pdf, variant.Annotation));
                }

                WriteFile(outDir, $"pdf/{v.Id}.pdf", variant.Pdf);
                WriteFile(outDir, $"annotations/{v.Id}.json", Json.ToBytes(variant.Annotation));
                if (_config.WritePagePngs)
                {
                    var rasterPages = variant
                        .Annotation.Pages.Where(p => p.Kind == PageKind.Raster)
                        .Select(p => p.Index)
                        .ToList();
                    for (var i = 0; i < variant.PageImages.Count; i++)
                    {
                        WriteFile(
                            outDir,
                            $"pages/{v.Id}/p{rasterPages[i]:000}.png",
                            Png(variant.PageImages[i])
                        );
                    }
                }

                foreach (var img in variant.PageImages)
                {
                    img.Dispose();
                }

                var spec = parent.Spec with { Split = v.Split };
                yield return (
                    Record(
                        spec,
                        v.Id,
                        v.ParentId,
                        variant.Degradation,
                        variant.Kind,
                        variant.Annotation.Pages.Count,
                        $"pdf/{v.Id}.pdf",
                        variant.Pdf,
                        world.Id,
                        null
                    ),
                    variant.Annotation.Pages.Count,
                    problems
                );
            }
        }

        private static DocumentRecord Record(
            DocumentSpec spec,
            string id,
            string? parent,
            DegradationRecord? degradation,
            DocumentKind kind,
            int pages,
            string file,
            byte[] bytes,
            string worldId,
            string? xmlFile
        ) =>
            new()
            {
                Id = id,
                Class = spec.Class,
                Subtype = spec.Subtype,
                Family =
                    spec.Xml == XmlMode.XmlOnly && parent is null ? "xrechnung_cii" : spec.Family,
                SupplierId = spec.SupplierId,
                IssuerId = spec.Issuer.Id,
                WorldId = worldId,
                TransactionIds = spec.TransactionIds,
                CleanParentId = parent,
                Degradation = degradation,
                Kind = kind,
                Language = spec.Style.Locale.Language,
                PageCount = pages,
                File = file,
                Sha256 = Sha256Hex.Of(bytes),
                XmlFile = xmlFile,
                Conformance = xmlFile is null ? null : CiiXml.Conformance,
                Split = spec.Split,
            };

        private static byte[] Png(SKBitmap bmp)
        {
            using var data = bmp.Encode(SKEncodedImageFormat.Png, 6);
            return data.ToArray();
        }

        private static void WriteFile(string outDir, string relative, byte[] bytes) =>
            AtomicFile.Write(SafePath.Under(outDir, relative), bytes);
    }
}

/// <summary>Reads the current commit from <c>.git</c> without starting a process.</summary>
public static class GitInfo
{
    public static string? Commit(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var git = Path.Combine(dir.FullName, ".git");
            if (!Directory.Exists(git))
            {
                continue;
            }

            var head = File.ReadAllText(Path.Combine(git, "HEAD"), Encoding.UTF8).Trim();
            if (!head.StartsWith("ref: ", StringComparison.Ordinal))
            {
                return head;
            }

            var refName = head[5..];
            var refPath = Path.Combine(git, refName.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(refPath))
            {
                return File.ReadAllText(refPath, Encoding.UTF8).Trim();
            }

            var packed = Path.Combine(git, "packed-refs");
            if (File.Exists(packed))
            {
                foreach (var line in File.ReadLines(packed))
                {
                    if (line.EndsWith(" " + refName, StringComparison.Ordinal))
                    {
                        return line[..line.IndexOf(' ', StringComparison.Ordinal)];
                    }
                }
            }

            return null;
        }

        return null;
    }
}

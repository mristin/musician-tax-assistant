using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Ingestion;
using MusicianTax.Ingestion.Pdf;
using MusicianTax.Rendering;
using MusicianTax.Schema;
using MusicianTax.Synthesis;
using UglyToad.PdfPig;

namespace MusicianTax.Dataset;

/// <summary>The result of one quality gate.</summary>
public sealed record GateResult(
    string Name,
    string Status,
    int Checked,
    IReadOnlyList<string> Problems,
    string? Note = null
)
{
    public const string Pass = "pass";
    public const string Fail = "fail";
    public const string Skipped = "skipped";

    /// <summary>Only the first problems are kept in reports.</summary>
    public const int MaxListed = 50;
}

/// <summary>The quality gates of DESIGN.md §6.14 over a generated dataset.</summary>
public static class DatasetValidator
{
    /// <summary>The dataset size from which every family and per-split class must occur.</summary>
    public const int FullCoverageMinimum = 200;

    /// <summary>Run every gate; the dataset passes if no gate fails.</summary>
    public static IReadOnlyList<GateResult> Validate(string dir, Action<string>? progress = null)
    {
        var data = DatasetFiles.Load(dir);
        var gates = new List<GateResult>();
        void Run(string name, Func<GateResult> gate)
        {
            progress?.Invoke(name);
            gates.Add(gate());
        }

        Run("arithmetic", () => Arithmetic(data));
        Run("currency", () => CurrencyConsistency(data));
        Run("links", () => Links(data));
        Run("annotation_bounds", () => Bounds(data));
        Run("source_spans", () => SourceSpans(data));
        Run("token_pdf_agreement", () => TokenPdfAgreement(data));
        Run("renderability", () => Renderability(data));
        Run("split_leakage", () => Leakage(data));
        Run("coverage", () => Coverage(data));
        Run("marker_independence", () => MarkerIndependence(data));
        Run("token_overlap", () => TokenOverlap(data));
        var ink = data
            .RunProblems.Where(p => p.StartsWith(InkCheck.Prefix, StringComparison.Ordinal))
            .ToList();
        gates.Add(
            new GateResult(
                "raster_ink",
                ink.Count == 0 ? GateResult.Pass : GateResult.Fail,
                data.Documents.Count(d => d.Kind is DocumentKind.Raster or DocumentKind.Mixed),
                [.. ink.Take(GateResult.MaxListed)],
                data.RunProblems.Count == 0 && !data.HasRunReport
                    ? "no reports/generation.json: ink was not checked"
                    : "checked during generation; see reports/generation.json"
            )
        );
        gates.Add(
            new GateResult(
                "determinism",
                GateResult.Skipped,
                0,
                [],
                "checked by `mtax synth compare` and the fixture test"
            )
        );
        return gates;
    }

    private static GateResult Result(
        string name,
        int checkedCount,
        List<string> problems,
        string? note = null
    ) =>
        new(
            name,
            problems.Count == 0 ? GateResult.Pass : GateResult.Fail,
            checkedCount,
            [.. problems.Take(GateResult.MaxListed)],
            problems.Count > GateResult.MaxListed
                ? $"{problems.Count} problems, first {GateResult.MaxListed} listed"
                    + (note is null ? "" : "; " + note)
                : note
        );

    private static GateResult Arithmetic(DatasetFiles d)
    {
        var problems = new List<string>();
        foreach (var t in d.Transactions)
        {
            problems.AddRange(TransactionMath.Verify(t).Select(p => $"{t.Id}: {p}"));
        }

        foreach (var (id, a) in d.Annotations)
        {
            var f = a.Fields;
            if (a.DeliberatelyInconsistent)
            {
                if (a.HardCases.Count == 0)
                {
                    problems.Add($"{id}: inconsistent but no hard case is declared");
                }

                continue;
            }

            if (
                f.NetTotal is FieldValue<Money>.Present n
                && f.VatTotal is FieldValue<Money>.Present v
                && f.GrossTotal is FieldValue<Money>.Present g
                && n.Value + v.Value != g.Value
            )
            {
                problems.Add($"{id}: net {n.Value} + VAT {v.Value} ≠ gross {g.Value}");
            }

            if (
                f.OpeningBalance is FieldValue<Money>.Present o
                && f.ClosingBalance is FieldValue<Money>.Present c
            )
            {
                var sum = o.Value;
                var complete = true;
                foreach (var line in f.StatementLines)
                {
                    if (line.Amount is FieldValue<Money>.Present amount)
                    {
                        sum += amount.Value;
                    }
                    else
                    {
                        complete = false;
                    }
                }

                if (complete && sum != c.Value)
                {
                    problems.Add($"{id}: opening balance plus lines {sum} ≠ closing {c.Value}");
                }
            }
        }

        return Result("arithmetic", d.Transactions.Count + d.Annotations.Count, problems);
    }

    private static GateResult CurrencyConsistency(DatasetFiles d)
    {
        var problems = new List<string>();
        foreach (var t in d.Transactions)
        {
            var currencies = t
                .Lines.Select(l => l.LineTotal.Currency)
                .Concat(t.VatGroups.SelectMany(g => new[] { g.Net.Currency, g.Vat.Currency }))
                .Append(t.GrossTotal.Currency)
                .Distinct()
                .ToList();
            if (currencies.Count != 1 || currencies[0] != t.Currency)
            {
                problems.Add($"{t.Id}: mixed currencies {string.Join(",", currencies)}");
            }
        }

        return Result("currency", d.Transactions.Count, problems);
    }

    private static GateResult Links(DatasetFiles d)
    {
        var problems = new List<string>();
        var docs = d
            .Documents.Where(x => x.CleanParentId is null)
            .Select(x => (x.Id, x.TransactionIds));
        problems.AddRange(LedgerValidator.Validate(d.Transactions, d.Payments, docs, d.Parties));
        var ids = d.Documents.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var doc in d.Documents)
        {
            if (doc.CleanParentId is { } p && !ids.Contains(p))
            {
                problems.Add($"{doc.Id}: clean parent {p} does not exist");
            }

            if (!d.Annotations.ContainsKey(doc.Id))
            {
                problems.Add($"{doc.Id}: no annotation");
            }

            if (!File.Exists(Path.Combine(d.Dir, doc.File)))
            {
                problems.Add($"{doc.Id}: missing file {doc.File}");
            }
            else if (Sha256Hex.OfFile(Path.Combine(d.Dir, doc.File)) != doc.Sha256)
            {
                problems.Add($"{doc.Id}: SHA-256 of {doc.File} differs from documents.jsonl");
            }
        }

        return Result("links", d.Documents.Count, problems);
    }

    private static GateResult Bounds(DatasetFiles d)
    {
        var problems = new List<string>();
        static bool In(BBox b) =>
            b.X0 >= 0 && b.Y0 >= 0 && b.X1 <= 1 && b.Y1 <= 1 && b.X0 <= b.X1 && b.Y0 <= b.Y1;
        foreach (var (id, a) in d.Annotations)
        {
            var pages = a.Pages.Select(p => p.Index).ToHashSet();
            foreach (var t in a.Tokens)
            {
                if (!pages.Contains(t.Page))
                {
                    problems.Add($"{id}: token {t.Id} on missing page {t.Page}");
                }

                if (!In(t.Box))
                {
                    problems.Add($"{id}: token {t.Id} box {t.Box} outside [0,1]");
                }

                if (t.Visibility == Visibility.Visible && t.Box.Area <= 0)
                {
                    problems.Add($"{id}: visible token {t.Id} has an empty box");
                }
            }
        }

        return Result("annotation_bounds", d.Annotations.Count, problems);
    }

    private static GateResult SourceSpans(DatasetFiles d)
    {
        var problems = new List<string>();
        var count = 0;
        foreach (var (id, a) in d.Annotations)
        {
            var tokens = a.Tokens.ToDictionary(t => t.Id, StringComparer.Ordinal);
            var fields = JsonSerializer.SerializeToNode(a.Fields, Json.Compact)!;
            foreach (var (path, node) in Walk(fields, "fields"))
            {
                if (node["state"]?.GetValue<string>() != "present")
                {
                    continue;
                }

                count++;
                var visible = node["visible_text"]?.GetValue<string>() ?? "";
                var evidence = node["evidence"]?.AsArray() ?? [];
                if (evidence.Count == 0)
                {
                    if (a.Pages.Count > 0)
                    {
                        problems.Add($"{id}: {path} is present without evidence");
                    }

                    continue;
                }

                var texts = new List<string>();
                foreach (var ev in evidence)
                {
                    var ids = ev!["token_ids"]!
                        .AsArray()
                        .Select(x => x!.GetValue<string>())
                        .ToList();
                    if (ids.Any(t => !tokens.ContainsKey(t)))
                    {
                        problems.Add($"{id}: {path} cites a missing token");
                        continue;
                    }

                    texts.Add(string.Join(" ", ids.Select(t => tokens[t].Text)));
                }

                if (!texts.Contains(visible, StringComparer.Ordinal))
                {
                    problems.Add(
                        $"{id}: {path} visible text '{visible}' ≠ evidence '{string.Join(" | ", texts)}'"
                    );
                }
            }
        }

        return Result("source_spans", count, problems);
    }

    private static IEnumerable<(string Path, JsonObject Node)> Walk(JsonNode? node, string path)
    {
        switch (node)
        {
            case JsonObject o when o.ContainsKey("state"):
                yield return (path, o);
                break;
            case JsonObject o:
                foreach (var (k, v) in o)
                {
                    foreach (var x in Walk(v, $"{path}.{k}"))
                    {
                        yield return x;
                    }
                }

                break;
            case JsonArray arr:
                for (var i = 0; i < arr.Count; i++)
                {
                    foreach (var x in Walk(arr[i], $"{path}[{i}]"))
                    {
                        yield return x;
                    }
                }

                break;
        }
    }

    private static GateResult TokenPdfAgreement(DatasetFiles d)
    {
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        var docs = d
            .Documents.Where(x =>
                x.File.EndsWith(".pdf", StringComparison.Ordinal)
                && x.Kind is DocumentKind.Native or DocumentKind.Mixed or DocumentKind.Xml
            )
            .ToList();
        Parallel.ForEach(docs, doc =>
        {
            var pdf = File.ReadAllBytes(Path.Combine(d.Dir, doc.File));
            foreach (var p in PdfVerifier.Verify(pdf, d.Annotations[doc.Id]))
            {
                problems.Add(p);
            }
        });
        return Result(
            "token_pdf_agreement",
            docs.Count,
            [.. problems.Order(StringComparer.Ordinal)]
        );
    }

    /// <summary>Resolution of the PDFium check: enough to see ink, cheap to render.</summary>
    internal const int RenderabilityDpi = 36;

    private static GateResult Renderability(DatasetFiles d)
    {
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        var docs = d
            .Documents.Where(x => x.File.EndsWith(".pdf", StringComparison.Ordinal))
            .ToList();
        var limits = new IngestionLimits();
        Parallel.ForEach(docs, doc =>
        {
            var bytes = File.ReadAllBytes(Path.Combine(d.Dir, doc.File));
            var sizes = new List<(double W, double H)>();
            try
            {
                using var pdf = PdfDocument.Open(bytes);
                if (pdf.NumberOfPages != doc.PageCount)
                {
                    problems.Add($"{doc.Id}: {pdf.NumberOfPages} pages, expected {doc.PageCount}");
                }

                for (var i = 1; i <= pdf.NumberOfPages; i++)
                {
                    var page = pdf.GetPage(i);
                    _ = page.Letters.Count;
                    sizes.Add((page.Width, page.Height));
                }
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                problems.Add($"{doc.Id}: PdfPig cannot open it: {e.Message}");
                return;
            }

            try
            {
                using var renderer = PdfiumRenderer.Open(bytes);
                if (renderer.PageCount != sizes.Count)
                {
                    problems.Add(
                        $"{doc.Id}: PDFium sees {renderer.PageCount} pages, PdfPig {sizes.Count}"
                    );
                    return;
                }

                for (var i = 1; i <= renderer.PageCount; i++)
                {
                    var (w, h) = renderer.PageSize(i);
                    if (Math.Abs(w - sizes[i - 1].W) > 0.5 || Math.Abs(h - sizes[i - 1].H) > 0.5)
                    {
                        problems.Add(
                            $"{doc.Id} p{i}: PDFium page size {w:F1}x{h:F1} != PdfPig {sizes[i - 1].W:F1}x{sizes[i - 1].H:F1}"
                        );
                    }

                    var (pw, ph, _) = PdfiumRenderer.PixelSize(
                        w,
                        h,
                        RenderabilityDpi,
                        limits.MaxPagePixels
                    );
                    var image = renderer.Render(i, pw, ph);
                    if (!HasInk(image))
                    {
                        problems.Add($"{doc.Id} p{i}: PDFium renders an empty page");
                    }
                }
            }
            catch (IngestionException e)
            {
                problems.Add($"{doc.Id}: PDFium cannot render it: {e.Message}");
            }
        });

        return Result(
            "renderability",
            docs.Count,
            [.. problems.Order(StringComparer.Ordinal)],
            $"PdfPig opens every page; PDFium renders every page at {RenderabilityDpi} dpi and finds ink"
        );
    }

    /// <summary>Whether a rendered page has any pixel that is clearly not white.</summary>
    private static bool HasInk(RenderedPage image)
    {
        var px = image.Bgra;
        for (var i = 0; i + 2 < px.Length; i += 4)
        {
            if (px[i] < 200 || px[i + 1] < 200 || px[i + 2] < 200)
            {
                return true;
            }
        }

        return false;
    }

    private static GateResult Leakage(DatasetFiles d)
    {
        var problems = new List<string>();
        void Unique<TKey>(string what, IEnumerable<(TKey Key, string Split)> pairs)
            where TKey : notnull
        {
            foreach (var g in pairs.GroupBy(p => p.Key))
            {
                var splits = g.Select(x => x.Split).Distinct(StringComparer.Ordinal).ToList();
                if (splits.Count > 1)
                {
                    problems.Add($"{what} {g.Key} occurs in {string.Join(", ", splits)}");
                }
            }
        }

        Unique("world", d.Documents.Select(x => (x.WorldId, x.Split)));
        Unique(
            "transaction",
            d.Documents.SelectMany(x => x.TransactionIds.Select(t => (t, x.Split)))
        );
        var bySplit = d.Documents.ToDictionary(x => x.Id, x => x.Split, StringComparer.Ordinal);
        foreach (var doc in d.Documents.Where(x => x.CleanParentId is not null))
        {
            if (bySplit[doc.CleanParentId!] != doc.Split)
            {
                problems.Add(
                    $"{doc.Id}: split {doc.Split}, clean parent in {bySplit[doc.CleanParentId!]}"
                );
            }
        }

        Unique("content", d.Documents.Select(x => (x.Sha256, x.Split)));
        var heldOutSuppliers = d.Manifest.HeldOutSuppliers.ToHashSet(StringComparer.Ordinal);
        var heldOutFamilies = d.Manifest.HeldOutFamilies.ToHashSet(StringComparer.Ordinal);
        var validationFamilies = d.Manifest.ValidationFamilies.ToHashSet(StringComparer.Ordinal);
        foreach (var doc in d.Documents)
        {
            var supplier = doc.SupplierId is { } s && heldOutSuppliers.Contains(s);
            if (supplier && !Splits.UsesHeldOutSuppliers(doc.Split))
            {
                problems.Add($"{doc.Id}: held-out supplier {doc.SupplierId} in {doc.Split}");
            }

            if (heldOutFamilies.Contains(doc.Family) && !Splits.UsesHeldOutFamilies(doc.Split))
            {
                problems.Add($"{doc.Id}: held-out family {doc.Family} in {doc.Split}");
            }

            if (
                validationFamilies.Contains(doc.Family) && !Splits.UsesValidationFamilies(doc.Split)
            )
            {
                problems.Add($"{doc.Id}: validation family {doc.Family} in {doc.Split}");
            }
        }

        foreach (var w in d.Worlds)
        {
            if (d.WorldSplits.TryGetValue(w.Key, out var s) && s != w.Value)
            {
                problems.Add($"world {w.Key}: split table says {s}, documents say {w.Value}");
            }
        }

        return Result("split_leakage", d.Documents.Count, problems);
    }

    private static GateResult Coverage(DatasetFiles d)
    {
        var problems = new List<string>();
        var classes = d.Documents.Select(x => x.Class).ToHashSet();
        foreach (var c in Enum.GetValues<DocumentClass>().Where(c => !classes.Contains(c)))
        {
            problems.Add($"class {c} has no document");
        }

        // Every family and every class in every split are required only for datasets that
        // are large enough to contain them (not for the ~30-document fixture).
        var full = d.Documents.Count >= FullCoverageMinimum;
        var families = d.Documents.Select(x => x.Family).ToHashSet(StringComparer.Ordinal);
        foreach (var f in Families.Core.Where(f => full && !families.Contains(f)))
        {
            problems.Add($"family {f} has no document");
        }

        var languages = d.Documents.Select(x => x.Language).ToHashSet(StringComparer.Ordinal);
        foreach (var l in new[] { "de", "en" }.Where(l => !languages.Contains(l)))
        {
            problems.Add($"language {l} has no document");
        }

        var kinds = d.Documents.Select(x => x.Kind).ToHashSet();
        foreach (var k in Enum.GetValues<DocumentKind>().Where(k => !kinds.Contains(k)))
        {
            problems.Add($"kind {k} has no document");
        }

        var tiers = d
            .Documents.Select(x => x.Degradation?.Severity ?? SeverityTier.None)
            .ToHashSet();
        foreach (var t in Enum.GetValues<SeverityTier>().Where(t => !tiers.Contains(t)))
        {
            problems.Add($"severity tier {t} has no document");
        }

        foreach (
            var split in d.Manifest.DocumentsPerSplit.Keys.Where(s =>
                full && s != Splits.TestUnknown
            )
        )
        {
            var present = d.Documents.Where(x => x.Split == split).Select(x => x.Class).ToHashSet();
            foreach (
                var c in Enum.GetValues<DocumentClass>()
                    .Where(c => c != DocumentClass.Unknown && !present.Contains(c))
            )
            {
                problems.Add($"split {split} has no {c} document");
            }
        }

        return Result(
            "coverage",
            d.Documents.Count,
            problems,
            full
                ? null
                : $"fewer than {FullCoverageMinimum} documents: families and per-split classes not required"
        );
    }

    private static GateResult MarkerIndependence(DatasetFiles d)
    {
        // The marker's corner must not predict the class: per class, the share of each
        // corner must stay close to the overall share.
        var corners = new List<(DocumentClass Class, string Corner)>();
        var problems = new List<string>();
        foreach (var doc in d.Documents.Where(x => x.CleanParentId is null && x.PageCount > 0))
        {
            var marker = d.Annotations[doc.Id]
                .Tokens.Where(t => t.IsSyntheticMarker && t.Page == 1)
                .ToList();
            if (marker.Count == 0)
            {
                problems.Add($"{doc.Id}: no synthetic marker on page 1");
                continue;
            }

            var cx = marker.Average(t => (t.Box.X0 + t.Box.X1) / 2);
            var cy = marker.Average(t => (t.Box.Y0 + t.Box.Y1) / 2);
            corners.Add(
                (doc.Class, (cy < 0.5 ? "top" : "bottom") + "_" + (cx < 0.5 ? "left" : "right"))
            );
        }

        var overall = corners
            .GroupBy(c => c.Corner)
            .ToDictionary(
                g => g.Key,
                g => (double)g.Count() / Math.Max(1, corners.Count),
                StringComparer.Ordinal
            );
        foreach (var g in corners.GroupBy(c => c.Class))
        {
            var n = g.Count();
            if (n < 40)
            {
                continue;
            }

            foreach (var (corner, share) in overall)
            {
                var local = (double)g.Count(x => x.Corner == corner) / n;
                var tolerance = 4 * Math.Sqrt(share * (1 - share) / n);
                if (Math.Abs(local - share) > Math.Max(0.08, tolerance))
                {
                    problems.Add(
                        $"class {g.Key}: marker corner {corner} share {local:F2}, overall {share:F2}"
                    );
                }
            }
        }

        return Result("marker_independence", corners.Count, problems);
    }

    private static GateResult TokenOverlap(DatasetFiles d)
    {
        // Clean native tokens on the same page must not overlap noticeably (it would mean
        // text drawn over text, which the layout engine must prevent except for hard cases).
        var problems = new List<string>();
        var count = 0;
        foreach (var doc in d.Documents.Where(x => x.CleanParentId is null && x.PageCount > 0))
        {
            var a = d.Annotations[doc.Id];
            if (a.HardCases.Contains("correction_overlay"))
            {
                continue;
            }

            count++;
            foreach (var page in a.Tokens.GroupBy(t => t.Page))
            {
                var list = page.OrderBy(t => t.Box.Y0).ToList();
                for (var i = 0; i < list.Count; i++)
                {
                    for (var j = i + 1; j < list.Count && list[j].Box.Y0 < list[i].Box.Y1; j++)
                    {
                        var iw =
                            Math.Min(list[i].Box.X1, list[j].Box.X1)
                            - Math.Max(list[i].Box.X0, list[j].Box.X0);
                        var ih =
                            Math.Min(list[i].Box.Y1, list[j].Box.Y1)
                            - Math.Max(list[i].Box.Y0, list[j].Box.Y0);
                        if (
                            iw > 0
                            && ih > 0
                            && iw * ih > 0.3 * Math.Min(list[i].Box.Area, list[j].Box.Area)
                        )
                        {
                            problems.Add(
                                $"{doc.Id} p{page.Key}: '{list[i].Text}' overlaps '{list[j].Text}'"
                            );
                        }
                    }
                }
            }
        }

        return Result("token_overlap", count, problems);
    }
}

/// <summary>A generated dataset loaded from disk.</summary>
public sealed class DatasetFiles
{
    public required string Dir { get; init; }

    public required DatasetManifest Manifest { get; init; }

    public required List<Party> Parties { get; init; }

    public required List<EconomicTransaction> Transactions { get; init; }

    public required List<PaymentEvent> Payments { get; init; }

    public required List<DocumentRecord> Documents { get; init; }

    public required Dictionary<string, DocumentAnnotation> Annotations { get; init; }

    public required Dictionary<string, string> WorldSplits { get; init; }

    public required Dictionary<string, string> Worlds { get; init; }

    public required List<string> RunProblems { get; init; }

    public required bool HasRunReport { get; init; }

    public static DatasetFiles Load(string dir)
    {
        var docs = Json.ReadJsonLines<DocumentRecord>(Path.Combine(dir, "documents.jsonl"));
        var annotations = new Dictionary<string, DocumentAnnotation>(StringComparer.Ordinal);
        foreach (var doc in docs)
        {
            var path = Path.Combine(dir, "annotations", doc.Id + ".json");
            if (File.Exists(path))
            {
                annotations[doc.Id] = Json.Read<DocumentAnnotation>(path);
            }
        }

        var splits = Json.ReadJsonLines<SplitRecord>(Path.Combine(dir, "splits.jsonl"));
        var runPath = Path.Combine(dir, "reports", "generation.json");
        var runProblems = new List<string>();
        if (File.Exists(runPath))
        {
            var run = JsonNode.Parse(File.ReadAllText(runPath));
            runProblems.AddRange(
                run?["problems"]?.AsArray().Select(x => x!.GetValue<string>()) ?? []
            );
        }

        return new DatasetFiles
        {
            Dir = dir,
            Manifest = Json.Read<DatasetManifest>(Path.Combine(dir, "dataset.json")),
            Parties = Json.ReadJsonLines<Party>(Path.Combine(dir, "parties.jsonl")),
            Transactions = Json.ReadJsonLines<EconomicTransaction>(
                Path.Combine(dir, "transactions.jsonl")
            ),
            Payments = Json.ReadJsonLines<PaymentEvent>(Path.Combine(dir, "payments.jsonl")),
            Documents = docs,
            Annotations = annotations,
            WorldSplits = splits
                .Where(s => s.Kind == "world")
                .ToDictionary(s => s.Id, s => s.Split, StringComparer.Ordinal),
            Worlds = docs.GroupBy(x => x.WorldId)
                .ToDictionary(g => g.Key, g => g.First().Split, StringComparer.Ordinal),
            RunProblems = runProblems,
            HasRunReport = File.Exists(runPath),
        };
    }
}

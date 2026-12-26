using System.Globalization;
using System.Text;
using MusicianTax.Schema;
using SkiaSharp;
using UglyToad.PdfPig;

namespace MusicianTax.Dataset;

/// <summary>
/// Human-readable reports (DESIGN.md §6.14): distributions, field coverage, degradation
/// statistics, throughput, a stratified contact sheet and overlay pages.
/// </summary>
public static class DatasetReport
{
    /// <summary>Write <c>reports/quality.json</c> and <c>reports/quality.md</c> from gate results.</summary>
    public static void WriteQuality(string dir, IReadOnlyList<GateResult> gates)
    {
        AtomicFile.Write(Path.Combine(dir, "reports", "quality.json"), Json.ToBytes(gates));
        var sb = new StringBuilder();
        sb.Append(
            "# Quality gates\n\n| Gate | Status | Checked | Problems | Note |\n|---|---|---:|---:|---|\n"
        );
        foreach (var g in gates)
        {
            sb.Append(
                CultureInfo.InvariantCulture,
                $"| {g.Name} | {g.Status} | {g.Checked} | {g.Problems.Count} | {g.Note ?? ""} |\n"
            );
        }

        foreach (var g in gates.Where(g => g.Problems.Count > 0))
        {
            sb.Append(CultureInfo.InvariantCulture, $"\n## {g.Name}\n\n");
            foreach (var p in g.Problems)
            {
                sb.Append("- ")
                    .Append(p.Replace("|", "\\|", StringComparison.Ordinal))
                    .Append('\n');
            }
        }

        AtomicFile.Write(
            Path.Combine(dir, "reports", "quality.md"),
            Encoding.UTF8.GetBytes(sb.ToString())
        );
    }

    /// <summary>Write the statistics report and the contact sheets.</summary>
    public static string Write(string dir)
    {
        var d = DatasetFiles.Load(dir);
        var sb = new StringBuilder();
        var docs = d.Documents;
        sb.Append(CultureInfo.InvariantCulture, $"# Dataset report: {d.Manifest.Name}\n\n");
        sb.Append(
            CultureInfo.InvariantCulture,
            $"Generator {d.Manifest.GeneratorVersion}, seed {d.Manifest.Seed}, {d.Manifest.WorldCount} worlds, {docs.Count} documents, {docs.Sum(x => x.PageCount)} pages.\n\n"
        );
        var run = Path.Combine(dir, "reports", "run.json");
        if (File.Exists(run))
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(run))!;
            sb.Append(
                CultureInfo.InvariantCulture,
                $"Throughput: {node["documents_per_second"]} documents/s, {node["pages_per_second"]} pages/s ({node["elapsed_seconds"]} s with {node["parallelism"]} threads).\n\n"
            );
        }

        Table(
            sb,
            "Documents per split and class",
            docs,
            x => x.Split,
            x => Snake(x.Class.ToString())
        );
        Table(
            sb,
            "Documents per kind and severity",
            docs,
            x => Snake(x.Kind.ToString()),
            x => Snake((x.Degradation?.Severity ?? SeverityTier.None).ToString())
        );
        Table(sb, "Documents per family and language", docs, x => x.Family, x => x.Language);
        sb.Append(
            "## Layout diversity\n\n| Class | Families | Distinct issuers | Distinct suppliers |\n|---|---:|---:|---:|\n"
        );
        foreach (var g in docs.GroupBy(x => x.Class).OrderBy(g => g.Key))
        {
            sb.Append(
                CultureInfo.InvariantCulture,
                $"| {Snake(g.Key.ToString())} | {g.Select(x => x.Family).Distinct().Count()} | {g.Select(x => x.IssuerId).Distinct().Count()} | {g.Where(x => x.SupplierId is not null).Select(x => x.SupplierId).Distinct().Count()} |\n"
            );
        }

        sb.Append(
            "\n## Field states\n\n| Field | present | absent | illegible | ambiguous | not_applicable |\n|---|---:|---:|---:|---:|---:|\n"
        );
        var states = new SortedDictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        foreach (var a in d.Annotations.Values)
        {
            var node = System
                .Text.Json.JsonSerializer.SerializeToNode(a.Fields, Json.Compact)!
                .AsObject();
            foreach (var (k, v) in node)
            {
                if (v is System.Text.Json.Nodes.JsonObject o && o["state"] is { } s)
                {
                    var row = states.TryGetValue(k, out var r)
                        ? r
                        : states[k] = new Dictionary<string, int>(StringComparer.Ordinal);
                    var key = s.GetValue<string>();
                    row[key] = row.GetValueOrDefault(key) + 1;
                }
            }
        }

        foreach (var (k, row) in states)
        {
            sb.Append(
                CultureInfo.InvariantCulture,
                $"| {k} | {row.GetValueOrDefault("present")} | {row.GetValueOrDefault("absent")} | {row.GetValueOrDefault("illegible")} | {row.GetValueOrDefault("ambiguous")} | {row.GetValueOrDefault("not_applicable")} |\n"
            );
        }

        sb.Append(
            "\n## Token visibility in degraded documents\n\n| Severity | visible | partially_clipped | clipped | degraded |\n|---|---:|---:|---:|---:|\n"
        );
        foreach (
            var g in docs.Where(x => x.Degradation is not null)
                .GroupBy(x => x.Degradation!.Severity)
                .OrderBy(g => g.Key)
        )
        {
            var tokens = g.SelectMany(x => d.Annotations[x.Id].Tokens).ToList();
            int C(Visibility v) => tokens.Count(t => t.Visibility == v);
            sb.Append(
                CultureInfo.InvariantCulture,
                $"| {Snake(g.Key.ToString())} | {C(Visibility.Visible)} | {C(Visibility.PartiallyClipped)} | {C(Visibility.Clipped)} | {C(Visibility.Degraded)} |\n"
            );
        }

        sb.Append("\n## Hard cases\n\n| Hard case | Documents |\n|---|---:|\n");
        foreach (
            var g in d
                .Annotations.Values.SelectMany(a => a.HardCases)
                .GroupBy(x => x)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
        )
        {
            sb.Append(CultureInfo.InvariantCulture, $"| {g.Key} | {g.Count()} |\n");
        }

        var sheets = ContactSheets(d);
        sb.Append("\n## Contact sheets\n\n");
        foreach (var s in sheets)
        {
            sb.Append(CultureInfo.InvariantCulture, $"- `{s}`\n");
        }

        var text = sb.ToString();
        AtomicFile.Write(Path.Combine(dir, "reports", "report.md"), Encoding.UTF8.GetBytes(text));
        return text;
    }

    private static void Table(
        StringBuilder sb,
        string title,
        List<DocumentRecord> docs,
        Func<DocumentRecord, string> row,
        Func<DocumentRecord, string> col
    )
    {
        var cols = docs.Select(col).Distinct().Order(StringComparer.Ordinal).ToList();
        sb.Append(
            CultureInfo.InvariantCulture,
            $"## {title}\n\n| | {string.Join(" | ", cols)} | total |\n|---|{string.Concat(cols.Select(_ => "---:|"))}---:|\n"
        );
        foreach (var g in docs.GroupBy(row).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            sb.Append(
                CultureInfo.InvariantCulture,
                $"| {g.Key} | {string.Join(" | ", cols.Select(c => g.Count(x => col(x) == c)))} | {g.Count()} |\n"
            );
        }

        sb.Append('\n');
    }

    private static string Snake(string s) =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(s);

    /// <summary>
    /// One contact sheet per class: for each family and severity, the first page of one
    /// document. Raster pages show the embedded scan; native pages are redrawn from the
    /// annotation (token text at its box). Every page carries box overlays colored by role.
    /// </summary>
    private static List<string> ContactSheets(DatasetFiles d)
    {
        var written = new List<string>();
        const int thumbH = 420;
        foreach (var cls in d.Documents.Select(x => x.Class).Distinct().Order())
        {
            var picks = d
                .Documents.Where(x => x.Class == cls && x.PageCount > 0)
                .GroupBy(x => (x.Family, x.Degradation?.Severity ?? SeverityTier.None, x.Kind))
                .OrderBy(g => g.Key.Family, StringComparer.Ordinal)
                .ThenBy(g => g.Key.Item2)
                .ThenBy(g => g.Key.Kind)
                .Select(g => g.OrderBy(x => x.Id, StringComparer.Ordinal).First())
                .Take(24)
                .ToList();
            if (picks.Count == 0)
            {
                continue;
            }

            var thumbs = picks.Select(p => Page(d, p, 1, thumbH)).ToList();
            const int perRow = 8;
            var rows = (thumbs.Count + perRow - 1) / perRow;
            var cellW = thumbs.Max(t => t.Width) + 10;
            using var sheet = new SKBitmap(
                cellW * Math.Min(perRow, thumbs.Count),
                rows * (thumbH + 26)
            );
            using (var canvas = new SKCanvas(sheet))
            {
                canvas.Clear(new SKColor(230, 230, 230));
                using var font = new SKFont(SKTypeface.Default, 10);
                using var ink = new SKPaint { Color = SKColors.Black, IsAntialias = true };
                for (var i = 0; i < thumbs.Count; i++)
                {
                    var x = (i % perRow) * cellW;
                    var y = (i / perRow) * (thumbH + 26);
                    canvas.DrawBitmap(thumbs[i], x + 5, y + 4);
                    var p = picks[i];
                    canvas.DrawText(
                        $"{p.Family} · {Snake(p.Kind.ToString())} · {Snake((p.Degradation?.Severity ?? SeverityTier.None).ToString())}",
                        x + 5,
                        y + thumbH + 18,
                        font,
                        ink
                    );
                }
            }

            foreach (var t in thumbs)
            {
                t.Dispose();
            }

            var rel = $"reports/contact_sheet_{Snake(cls.ToString())}.png";
            using var data = sheet.Encode(SKEncodedImageFormat.Png, 6);
            AtomicFile.Write(Path.Combine(d.Dir, rel), data.ToArray());
            written.Add(rel);
        }

        // Full-size overlay pages for a few representative documents.
        foreach (
            var doc in d
                .Documents.Where(x => x.PageCount > 0)
                .GroupBy(x => x.Kind)
                .Select(g => g.OrderBy(x => x.Id, StringComparer.Ordinal).First())
        )
        {
            using var page = Page(d, doc, 1, 1400);
            using var data = page.Encode(SKEncodedImageFormat.Png, 6);
            var rel = $"reports/pages/{doc.Id}_p001.png";
            AtomicFile.Write(Path.Combine(d.Dir, rel), data.ToArray());
            written.Add(rel);
        }

        return written;
    }

    /// <summary>Draw one page with box overlays at the given height in pixels.</summary>
    public static SKBitmap Page(DatasetFiles d, DocumentRecord doc, int pageIndex, int height)
    {
        var a = d.Annotations[doc.Id];
        var page = a.Pages.First(p => p.Index == pageIndex);
        var width = (int)Math.Round(height * page.WidthPt / page.HeightPt);
        var bmp = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);
        var drewImage = false;
        if (page.Kind == PageKind.Raster)
        {
            using var pdf = PdfDocument.Open(Path.Combine(d.Dir, doc.File));
            var image = pdf.GetPage(pageIndex).GetImages().FirstOrDefault();
            if (image is not null)
            {
                var bytes = image.TryGetPng(out var png) ? png : image.RawBytes.ToArray();
                using var decoded = SKBitmap.Decode(bytes);
                if (decoded is not null)
                {
                    canvas.DrawBitmap(decoded, new SKRect(0, 0, width, height));
                    drewImage = true;
                }
            }
        }

        using var text = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        foreach (var t in a.Tokens.Where(t => t.Page == pageIndex))
        {
            var r = new SKRect(
                (float)(t.Box.X0 * width),
                (float)(t.Box.Y0 * height),
                (float)(t.Box.X1 * width),
                (float)(t.Box.Y1 * height)
            );
            if (!drewImage && r.Height > 0)
            {
                using var font = new SKFont(SKTypeface.Default, r.Height * 0.8f);
                var w = font.MeasureText(t.Text);
                font.ScaleX = w > 0 ? Math.Min(1.5f, r.Width / w) : 1;
                canvas.DrawText(t.Text, r.Left, r.Bottom - (r.Height * 0.2f), font, text);
            }

            var color =
                t.IsSyntheticMarker ? new SKColor(150, 150, 150)
                : t.Visibility is Visibility.Clipped or Visibility.Degraded ? new SKColor(220, 0, 0)
                : t.Role switch
                {
                    TokenRole.Value => new SKColor(0, 110, 230),
                    TokenRole.Label => new SKColor(0, 160, 60),
                    _ => new SKColor(255, 170, 0),
                };
            using var stroke = new SKPaint
            {
                Color = color.WithAlpha(180),
                IsStroke = true,
                StrokeWidth = 1,
            };
            if (t.Quad is { } q)
            {
                using var path = new SKPath();
                var pts = q
                    .Points.Select(p => new SKPoint((float)(p.X * width), (float)(p.Y * height)))
                    .ToArray();
                path.AddPoly(pts, close: true);
                canvas.DrawPath(path, stroke);
            }
            else
            {
                canvas.DrawRect(r, stroke);
            }
        }

        return bmp;
    }
}

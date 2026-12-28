using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Extraction;
using MusicianTax.Schema;
using Decoder = MusicianTax.Extraction.Decoder;

namespace MusicianTax.Templates;

/// <summary>When a template's reading replaces the model's (DESIGN.md §7.7.3).</summary>
public enum TemplatePolicy
{
    /// <summary>Every field the template locates and parses replaces the model's value.</summary>
    Override,

    /// <summary>
    /// The template only settles fields the model read as ambiguous or illegible (a field
    /// the model found absent stays absent: filling those added more errors than it fixed
    /// on validation).
    /// </summary>
    Resolve,

    /// <summary>
    /// <see cref="Resolve"/>, and in addition <see cref="Override"/> for the fields the model
    /// got wrong on the template's own reviewed documents
    /// (<see cref="DocumentTemplate.OverrideFields"/>). It has no parameter to tune.
    /// </summary>
    Adaptive,
}

/// <summary>Learns templates from reviewed documents and applies them (DESIGN.md §7.7).</summary>
public static class TemplateLearner
{
    /// <summary>Labels this far left of the value (page widths) still anchor it.</summary>
    public const double MaxLabelGap = 0.5;

    /// <summary>Most label words in an anchor.</summary>
    public const int MaxAnchorWords = 3;

    private static readonly IReadOnlyList<string> HeaderTags = [.. Tags.Names.Where(Tags.IsHeader)];

    private static bool HasLetter(string s) => s.Any(char.IsLetter);

    private static double Height(WordGraph g, int i) =>
        Math.Max(1e-4, g.Words[i].Box.Y1 - g.Words[i].Box.Y0);

    /// <summary>
    /// Learns (or updates) a template from a reviewed document: for each present header
    /// field, the label before it or above it, else its position.
    /// </summary>
    public static DocumentTemplate Learn(
        WordGraph graph,
        DocumentFields reviewed,
        string sourceSha256,
        Fingerprint fingerprint,
        DocumentTemplate? existing = null,
        IEnumerable<string>? modelErrors = null
    )
    {
        var node = JsonSerializer.SerializeToNode(reviewed, Json.Compact)!.AsObject();
        var rules = new SortedDictionary<string, FieldRule>(StringComparer.Ordinal);
        foreach (var r in existing?.Rules ?? [])
        {
            rules[r.Field] = r;
        }

        foreach (var tag in HeaderTags)
        {
            if (node[tag] is not JsonObject f || (string?)f["state"] != FieldStates.Present)
            {
                continue;
            }

            var evidence = f["evidence"].Deserialize<List<EvidenceRef>>(Json.Compact) ?? [];
            var value = ValueNodes(graph, evidence);
            if (value.Count == 0)
            {
                continue;
            }

            rules[tag] = RuleFor(graph, tag, value);
        }

        var changed =
            existing is null
            || existing.Rules.Count != rules.Count
            || existing.Rules.Zip(rules.Values).Any(p => p.First != p.Second);
        return new DocumentTemplate
        {
            Id = existing?.Id
                ?? "tpl_"
                    + Convert.ToHexStringLower(
                        SHA256.HashData(Encoding.UTF8.GetBytes(sourceSha256))
                    )[..16],
            Version = existing is null ? 1 : existing.Version + (changed ? 1 : 0),
            Fingerprint = existing?.Fingerprint ?? fingerprint.Encode(),
            Rules = [.. rules.Values],
            LearnedFrom = [.. existing?.LearnedFrom ?? [], sourceSha256],
            OverrideFields =
            [
                .. (existing?.OverrideFields ?? [])
                    .Concat((modelErrors ?? []).Where(rules.ContainsKey))
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal),
            ],
        };
    }

    private static List<int> ValueNodes(WordGraph g, List<EvidenceRef> evidence)
    {
        var result = new List<int>();
        for (var i = 0; i < g.Count; i++)
        {
            var w = g.Words[i];
            var cx = (w.Box.X0 + w.Box.X1) / 2;
            var cy = (w.Box.Y0 + w.Box.Y1) / 2;
            if (
                evidence.Any(e =>
                    e.Page == w.Page
                    && cx >= e.Box.X0 - 0.002
                    && cx <= e.Box.X1 + 0.002
                    && cy >= e.Box.Y0 - 0.002
                    && cy <= e.Box.Y1 + 0.002
                )
            )
            {
                result.Add(i);
            }
        }

        // Only the first row of a value (a wrapped name continues below its label).
        var first = result
            .OrderBy(i => g.Words[i].Page)
            .ThenBy(i => g.RowY[i])
            .ThenBy(i => g.Words[i].Box.X0)
            .ToList();
        if (first.Count == 0)
        {
            return first;
        }

        var line = g.LineOf[first[0]];
        return [.. first.Where(i => g.LineOf[i] == line).OrderBy(i => g.PositionInLine[i])];
    }

    private static BBox Union(WordGraph g, IEnumerable<int> nodes)
    {
        var boxes = nodes.Select(i => g.Words[i].Box).ToList();
        return new BBox(
            boxes.Min(b => b.X0),
            boxes.Min(b => b.Y0),
            boxes.Max(b => b.X1),
            boxes.Max(b => b.Y1)
        );
    }

    private static FieldRule RuleFor(WordGraph g, string tag, List<int> value)
    {
        var page = g.Words[value[0]].Page;
        var valueBox = Union(g, value);
        var lineNodes = g.Lines[g.LineOf[value[0]]];
        var pos = g.PositionInLine[value[0]];

        // A label just before the value in its row.
        var label = new List<int>();
        for (var p = pos - 1; p >= 0 && label.Count < MaxAnchorWords; p--)
        {
            var j = lineNodes[p];
            if (!HasLetter(g.Words[j].Text))
            {
                break;
            }

            var right = label.Count == 0 ? valueBox.X0 : g.Words[label[^1]].Box.X0;
            var gap = right - g.Words[j].Box.X1;
            if (gap > (label.Count == 0 ? MaxLabelGap : Decoder.JoinGap * Height(g, j)))
            {
                break;
            }

            label.Add(j);
        }

        if (label.Count > 0)
        {
            label.Reverse();
            return new FieldRule(
                tag,
                AnchorKind.Left,
                AnchorText(g, label),
                page,
                Union(g, label),
                valueBox,
                value.Count
            );
        }

        // A label in a row above that overlaps the value horizontally.
        var h = Height(g, value[0]);
        var above = Enumerable
            .Range(0, g.Count)
            .Where(j =>
                g.Words[j].Page == page
                && g.RowY[j] < g.RowY[value[0]] - (0.5 * h)
                && g.RowY[j] > g.RowY[value[0]] - (4 * h)
                && g.Words[j].Box.X1 > valueBox.X0
                && g.Words[j].Box.X0 < valueBox.X1
                && HasLetter(g.Words[j].Text)
            )
            .OrderByDescending(j => g.RowY[j])
            .ThenBy(j => g.Words[j].Box.X0)
            .FirstOrDefault(-1);
        if (above >= 0)
        {
            var row = g.Lines[g.LineOf[above]];
            var p = g.PositionInLine[above];
            var start = p;
            var end = p;
            while (
                start > 0
                && end - start + 1 < MaxAnchorWords
                && HasLetter(g.Words[row[start - 1]].Text)
                && g.Words[row[start]].Box.X0 - g.Words[row[start - 1]].Box.X1
                    <= Decoder.JoinGap * Height(g, above)
            )
            {
                start--;
            }

            while (
                end + 1 < row.Length
                && end - start + 1 < MaxAnchorWords
                && HasLetter(g.Words[row[end + 1]].Text)
                && g.Words[row[end + 1]].Box.X0 - g.Words[row[end]].Box.X1
                    <= Decoder.JoinGap * Height(g, above)
            )
            {
                end++;
            }

            var words = row[start..(end + 1)].ToList();
            return new FieldRule(
                tag,
                AnchorKind.Above,
                AnchorText(g, words),
                page,
                Union(g, words),
                valueBox,
                value.Count
            );
        }

        return new FieldRule(tag, AnchorKind.Position, "", page, valueBox, valueBox, value.Count);
    }

    private static string AnchorText(WordGraph g, List<int> nodes) =>
        string.Join(" ", nodes.Select(i => g.WordKeys[i]));

    /// <summary>The words each rule of the template points at in a document.</summary>
    public static SortedDictionary<string, int[]> Locate(WordGraph g, DocumentTemplate template)
    {
        var result = new SortedDictionary<string, int[]>(StringComparer.Ordinal);
        foreach (var rule in template.Rules)
        {
            var nodes = rule.Kind switch
            {
                AnchorKind.Position =>
                [
                    .. Enumerable
                        .Range(0, g.Count)
                        .Where(i =>
                        {
                            var b = g.Words[i].Box;
                            var cx = (b.X0 + b.X1) / 2;
                            var cy = (b.Y0 + b.Y1) / 2;
                            return g.Words[i].Page == rule.Page
                                && cx >= rule.ValueBox.X0 - 0.005
                                && cx <= rule.ValueBox.X1 + 0.005
                                && cy >= rule.ValueBox.Y0 - 0.005
                                && cy <= rule.ValueBox.Y1 + 0.005;
                        }),
                ],
                _ => FromAnchor(g, rule),
            };
            if (nodes.Count > 0)
            {
                result[rule.Field] = [.. nodes];
            }
        }

        return result;
    }

    private static List<int> FromAnchor(WordGraph g, FieldRule rule)
    {
        var keys = rule.Anchor.Split(' ');
        var best = (Line: -1, End: -1, Distance: double.MaxValue);
        var ax = (rule.AnchorBox.X0 + rule.AnchorBox.X1) / 2;
        var ay = (rule.AnchorBox.Y0 + rule.AnchorBox.Y1) / 2;
        for (var l = 0; l < g.Lines.Count; l++)
        {
            var row = g.Lines[l];
            for (var p = 0; p + keys.Length <= row.Length; p++)
            {
                var match = true;
                for (var k = 0; k < keys.Length && match; k++)
                {
                    match = g.WordKeys[row[p + k]] == keys[k];
                }

                if (!match)
                {
                    continue;
                }

                var first = g.Words[row[p]];
                var b = Union(g, row[p..(p + keys.Length)]);
                var d =
                    Math.Abs(((b.X0 + b.X1) / 2) - ax)
                    + Math.Abs(((b.Y0 + b.Y1) / 2) - ay)
                    + (first.Page == rule.Page ? 0 : 1);
                if (d < best.Distance)
                {
                    best = (l, p + keys.Length - 1, d);
                }
            }
        }

        if (best.Line < 0)
        {
            return [];
        }

        var anchorRow = g.Lines[best.Line];
        var anchorBox = Union(g, anchorRow[(best.End - keys.Length + 1)..(best.End + 1)]);
        var take = rule.ValueWords + 2;
        if (rule.Kind == AnchorKind.Left)
        {
            if (best.End + 1 >= anchorRow.Length)
            {
                return [];
            }

            var start = best.End + 1;
            if (g.Words[anchorRow[start]].Box.X0 - anchorBox.X1 > MaxLabelGap)
            {
                return [];
            }

            return Run(g, anchorRow, start, take);
        }

        // Above: the row at the learned vertical offset, the word nearest the learned left edge.
        var dy = rule.ValueBox.Y0 - rule.AnchorBox.Y0;
        var dx = rule.ValueBox.X0 - rule.AnchorBox.X0;
        var page = g.Words[anchorRow[0]].Page;
        var targetY = anchorBox.Y0 + dy;
        var targetX = anchorBox.X0 + dx;
        var h = Height(g, anchorRow[best.End]);
        var candidate = Enumerable
            .Range(0, g.Count)
            .Where(i => g.Words[i].Page == page && g.RowY[i] > g.RowY[anchorRow[0]] + (0.5 * h))
            .Select(i =>
                (
                    I: i,
                    D: Math.Abs(g.Words[i].Box.Y0 - targetY) + Math.Abs(g.Words[i].Box.X0 - targetX)
                )
            )
            .Where(c =>
                Math.Abs(g.Words[c.I].Box.Y0 - targetY) < 2 * h
                && Math.Abs(g.Words[c.I].Box.X0 - targetX) < 0.05
            )
            .OrderBy(c => c.D)
            .ThenBy(c => c.I)
            .Select(c => c.I)
            .FirstOrDefault(-1);
        if (candidate < 0)
        {
            return [];
        }

        return Run(g, g.Lines[g.LineOf[candidate]], g.PositionInLine[candidate], take);
    }

    private static List<int> Run(WordGraph g, int[] row, int start, int take)
    {
        var result = new List<int> { row[start] };
        for (var p = start + 1; p < row.Length && result.Count < take; p++)
        {
            var gap = g.Words[row[p]].Box.X0 - g.Words[row[p - 1]].Box.X1;
            if (gap > Decoder.JoinGap * Height(g, row[p]))
            {
                break;
            }

            result.Add(row[p]);
        }

        return result;
    }

    /// <summary>
    /// Tag probabilities with the located words set to their field (and the field's tag
    /// taken from every other word), for <see cref="DocumentExtractor.Extract"/>.
    /// </summary>
    public static float[] Adjust(
        WordGraph g,
        float[] probabilities,
        IReadOnlyDictionary<string, int[]> located
    )
    {
        var tags = Tags.Names.Count;
        var p = (float[])probabilities.Clone();
        foreach (var (field, nodes) in located)
        {
            var t = Tags.Index(field);
            for (var i = 0; i < g.Count; i++)
            {
                p[(i * tags) + Tags.Index(Tags.Outside)] += p[(i * tags) + t];
                p[(i * tags) + t] = 0;
            }

            foreach (var i in nodes)
            {
                Array.Clear(p, i * tags, tags);
                p[(i * tags) + t] = 1;
            }
        }

        return p;
    }

    /// <summary>
    /// Extracts with the model, then with the template, and combines them field by field
    /// as <paramref name="policy"/> says.
    /// </summary>
    public static DocumentExtraction Extract(
        DocumentExtractor extractor,
        IngestedDocument doc,
        string cls,
        UserProfile? profile,
        DocumentTemplate template,
        TemplatePolicy policy,
        string? subtype = null
    )
    {
        var model = extractor.Extract(doc, cls, profile, subtype: subtype);
        if (model.Source == ExtractionSource.EInvoice)
        {
            return model;
        }

        SortedDictionary<string, int[]> located = [];
        var withTemplate = extractor.Extract(
            doc,
            cls,
            profile,
            (g, probs) =>
            {
                located = Locate(g, template);
                return Adjust(g, probs, located);
            },
            subtype
        );
        var m = JsonSerializer.SerializeToNode(model.Fields, Json.Compact)!.AsObject();
        var t = JsonSerializer.SerializeToNode(withTemplate.Fields, Json.Compact)!.AsObject();
        var used = new List<string>();
        foreach (var field in located.Keys)
        {
            if (t[field] is not JsonObject tf || (string?)tf["state"] != FieldStates.Present)
            {
                continue;
            }

            var modelState = (string?)m[field]?["state"];
            var unresolved = modelState is FieldStates.Ambiguous or FieldStates.Illegible;
            if (
                policy == TemplatePolicy.Override
                || unresolved
                || (policy == TemplatePolicy.Adaptive && template.OverrideFields.Contains(field))
            )
            {
                m[field] = tf.DeepClone();
                used.Add(field);
            }
        }

        return model with
        {
            Fields = m.Deserialize<DocumentFields>(Json.Compact)!,
            Review =
            [
                .. model.Review.Where(r =>
                    !used.Any(u => r.EndsWith(":" + u, StringComparison.Ordinal))
                ),
                .. used.Select(u => "template:" + u),
            ],
        };
    }
}

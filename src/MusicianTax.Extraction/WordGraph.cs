using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>Train-only vocabularies of folded words and word shapes (DESIGN.md §7.5.3).</summary>
public sealed record ExtractionVocabulary
{
    /// <summary>Minimum number of train documents a word or shape must occur in.</summary>
    public const int MinDocumentFrequency = 3;

    /// <summary>ID of words not in the vocabulary.</summary>
    public const long Unknown = 1;

    public required IReadOnlyList<string> Words { get; init; }

    public required IReadOnlyList<string> Shapes { get; init; }

    [JsonIgnore]
    private Dictionary<string, long>? _words;

    [JsonIgnore]
    private Dictionary<string, long>? _shapes;

    public long WordId(string key) => Ids(ref _words, Words).GetValueOrDefault(key, Unknown);

    public long ShapeId(string key) => Ids(ref _shapes, Shapes).GetValueOrDefault(key, Unknown);

    /// <summary>SHA-256 of the canonical JSON.</summary>
    public string Hash() =>
        Convert.ToHexStringLower(SHA256.HashData(Json.ToBytes(this, indented: false)));

    public static ExtractionVocabulary Build(IEnumerable<WordGraph> trainGraphs)
    {
        var words = new Dictionary<string, int>(StringComparer.Ordinal);
        var shapes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var g in trainGraphs)
        {
            foreach (var w in g.WordKeys.Distinct(StringComparer.Ordinal))
            {
                words[w] = words.GetValueOrDefault(w) + 1;
            }

            foreach (var s in g.ShapeKeys.Distinct(StringComparer.Ordinal))
            {
                shapes[s] = shapes.GetValueOrDefault(s) + 1;
            }
        }

        return new ExtractionVocabulary
        {
            Words =
            [
                .. words
                    .Where(kv => kv.Value >= MinDocumentFrequency)
                    .Select(kv => kv.Key)
                    .Order(StringComparer.Ordinal),
            ],
            Shapes =
            [
                .. shapes
                    .Where(kv => kv.Value >= MinDocumentFrequency)
                    .Select(kv => kv.Key)
                    .Order(StringComparer.Ordinal),
            ],
        };
    }

    private static Dictionary<string, long> Ids(
        ref Dictionary<string, long>? cache,
        IReadOnlyList<string> list
    )
    {
        if (cache is null)
        {
            var d = new Dictionary<string, long>(list.Count, StringComparer.Ordinal);
            for (var i = 0; i < list.Count; i++)
            {
                d[list[i]] = i + 2;
            }

            cache = d;
        }

        return cache;
    }
}

/// <summary>
/// The words of a document as a graph (DESIGN.md §7.5.3): node features, edges with their
/// features, and the vocabulary keys of each word.
/// </summary>
public sealed class WordGraph
{
    public required IReadOnlyList<IngestedWord> Words { get; init; }

    /// <summary>Node features, row-major [nodes × <see cref="GraphBuilder.NodeNames"/>].</summary>
    public required float[] Dense { get; init; }

    public required IReadOnlyList<string> WordKeys { get; init; }

    public required IReadOnlyList<string> ShapeKeys { get; init; }

    public required int[] EdgeFrom { get; init; }

    public required int[] EdgeTo { get; init; }

    /// <summary>Edge features, row-major [edges × <see cref="GraphBuilder.EdgeNames"/>].</summary>
    public required float[] EdgeAttr { get; init; }

    /// <summary>For each node, the line it is on and its position in that line.</summary>
    public required int[] LineOf { get; init; }

    public required int[] PositionInLine { get; init; }

    /// <summary>The nodes of each line, left to right.</summary>
    public required IReadOnlyList<int[]> Lines { get; init; }

    /// <summary>
    /// The vertical centre of each word after removing the page's skew: words of one
    /// printed row have equal values even on a tilted scan.
    /// </summary>
    public required double[] RowY { get; init; }

    public int Count => Words.Count;

    public long[] WordIds(ExtractionVocabulary v) => [.. WordKeys.Select(v.WordId)];

    public long[] ShapeIds(ExtractionVocabulary v) => [.. ShapeKeys.Select(v.ShapeId)];
}

/// <summary>Builds <see cref="WordGraph"/>s.</summary>
public static class GraphBuilder
{
    public const int KNearest = 6;

    /// <summary>The classes in the order of their one-hot features.</summary>
    public static readonly IReadOnlyList<string> Classes =
    [
        "administrative",
        "bank_statement",
        "contract",
        "insurance",
        "invoice",
        "receipt",
        "royalty_statement",
        "unknown",
    ];

    private static readonly string[] Neighbours = ["left", "right", "above", "below"];

    private static readonly string[] Geometry =
    [
        "x0",
        "y0",
        "x1",
        "y1",
        "cx",
        "cy",
        "width",
        "height",
        "page_position",
        "first_page",
        "last_page",
        "log_pages",
        "font_size",
        "bold",
        "ocr",
        "confidence",
    ];

    private static readonly string[] Types =
    [
        "amount",
        "integer",
        "decimal",
        "date",
        "month_name",
        "year",
        "iban",
        "iban_part",
        "vat_id",
        "tax_number",
        "percent",
        "currency",
        "alpha_share",
        "digit_share",
        "upper_initial",
        "all_upper",
        "length",
        "colon",
        "self_name",
        "self_iban",
        "self_taxid",
    ];

    private static readonly string[] LineFeatures =
    [
        "line_position",
        "line_first",
        "line_last",
        "line_words",
        "line_amounts",
        "line_keywords",
    ];

    /// <summary>
    /// Layout-independent cues of names and address blocks: relative text height, the line's
    /// rank on the page, an address directly below, a legal form, the user's own block.
    /// </summary>
    private static readonly string[] BlockFeatures =
    [
        "height_rel_max",
        "height_rel_median",
        "line_index",
        "segment_alpha",
        "address_line",
        "address_below",
        "address_above",
        "legal_form",
        "self_block",
        "block_first",
        "signature_below",
        "contact_below",
        "self_elsewhere",
        "user_issues",
        "user_receives",
    ];

    /// <summary>Subtypes the user issues; for other known subtypes the user receives.</summary>
    private static readonly HashSet<string> IssuedByUser = new(StringComparer.Ordinal)
    {
        "invoice_outgoing",
        "cancellation",
    };

    private static readonly string[] NeighbourFeatures =
    [
        "exists",
        "amount",
        "date",
        "integer",
        "alpha_share",
        "gap",
    ];

    /// <summary>Names of the node features, in order.</summary>
    public static readonly IReadOnlyList<string> NodeNames =
    [
        .. Geometry,
        .. Types,
        .. LineFeatures,
        .. BlockFeatures,
        .. Lexicon.Groups.Select(g => "kw:" + g),
        .. Lexicon.Groups.Select(g => "left_kw:" + g),
        .. Lexicon.Groups.Select(g => "above_kw:" + g),
        .. Lexicon.Groups.Select(g => "header_kw:" + g),
        .. Neighbours.SelectMany(n => NeighbourFeatures.Select(f => $"{n}:{f}")),
        .. Classes.Select(c => "class:" + c),
    ];

    /// <summary>Names of the edge features, in order.</summary>
    public static readonly IReadOnlyList<string> EdgeNames =
    [
        "dx",
        "dy",
        "distance",
        "same_line",
        "x_overlap",
        "y_overlap",
        "line_edge",
        "vertical_edge",
        "knn_edge",
    ];

    /// <summary>
    /// Words of a document that are nodes: every word except the synthetic marker and the
    /// generator's note (the "(fiktiv)" suffix stays: it is part of printed names).
    /// </summary>
    public static bool[] NodeMask(IReadOnlyList<IngestedWord> words)
    {
        var keep = TextNormalizer.MarkerMask(words);
        for (var i = 0; i < words.Count; i++)
        {
            if (!keep[i] && TextNormalizer.Fold(words[i].Text).TrimEnd('.', ':') == "fiktiv")
            {
                keep[i] = true;
            }
        }

        return keep;
    }

    /// <param name="doc"></param>
    /// <param name="profile"></param>
    /// <param name="predictedClass"></param>    /// <param name="subtype">
    /// The predicted subtype, if known: it says whether the user issued the document, which
    /// decides which of two similar name-and-address blocks is the issuer's.
    /// </param>
    public static WordGraph Build(
        IngestedDocument doc,
        UserProfile? profile,
        string predictedClass,
        string? subtype = null
    )
    {
        var mask = NodeMask(doc.Words);
        var index = new int[doc.Words.Count];
        var words = new List<IngestedWord>();
        for (var i = 0; i < doc.Words.Count; i++)
        {
            index[i] = mask[i] ? words.Count : -1;
            if (mask[i])
            {
                words.Add(doc.Words[i]);
            }
        }

        var n = words.Count;
        var self = new int[n];
        if (profile is not null)
        {
            foreach (var t in TextNormalizer.Normalize(doc, profile).Tokens)
            {
                if (t.Kind == TokenKind.Word)
                {
                    continue;
                }

                for (var k = t.FirstWord; k < t.FirstWord + t.WordCount; k++)
                {
                    if (k < index.Length && index[k] >= 0)
                    {
                        self[index[k]] = (int)t.Kind;
                    }
                }
            }
        }

        // Deskew: the median baseline angle of the page's ingested lines (counter-clockwise,
        // degrees) tilts rows; rows are compared on the vertical centre with that tilt removed.
        var aspectOf = doc.Pages.ToDictionary(
            p => p.Index,
            p => p.HeightPt > 0 ? p.WidthPt / p.HeightPt : 0.707
        );
        var slope = new Dictionary<int, double>();
        foreach (var g in doc.Lines.GroupBy(l => l.Page))
        {
            var angles = g.Select(l => l.Angle).Order().ToList();
            var median = angles[angles.Count / 2];
            slope[g.Key] =
                Math.Abs(median) <= 10
                    ? -Math.Tan(median * Math.PI / 180) * aspectOf.GetValueOrDefault(g.Key, 0.707)
                    : 0;
        }

        var rowY = new double[n];
        for (var i = 0; i < n; i++)
        {
            var b = words[i].Box;
            rowY[i] =
                (b.Y0 + b.Y1) / 2 - slope.GetValueOrDefault(words[i].Page) * (b.X0 + b.X1) / 2;
        }

        // Visual rows (DESIGN.md §7.5.3): ingestion lines stop at block borders (a label
        // column and its value column are separate blocks), so rows are rebuilt from the
        // geometry: words whose deskewed vertical centres lie within half a word height of
        // the row's centre form one row, read left to right.
        var lineOf = new int[n];
        var lines = new List<int[]>();
        foreach (var page in Enumerable.Range(0, n).GroupBy(i => words[i].Page).OrderBy(g => g.Key))
        {
            var sorted = page.OrderBy(i => rowY[i]).ThenBy(i => words[i].Box.X0).ToList();
            var current = new List<int>();
            double center = 0;
            double height = 0;
            foreach (var i in sorted)
            {
                var b = words[i].Box;
                if (
                    current.Count > 0
                    && Math.Abs(rowY[i] - center) > 0.5 * Math.Max(height, b.Height)
                )
                {
                    lines.Add([.. current.OrderBy(k => words[k].Box.X0).ThenBy(k => k)]);
                    current.Clear();
                }

                current.Add(i);
                center = current.Average(k => rowY[k]);
                height = current.Max(k => words[k].Box.Height);
            }

            if (current.Count > 0)
            {
                lines.Add([.. current.OrderBy(k => words[k].Box.X0).ThenBy(k => k)]);
            }
        }

        for (var l = 0; l < lines.Count; l++)
        {
            foreach (var i in lines[l])
            {
                lineOf[i] = l;
            }
        }

        var position = new int[n];
        foreach (var l in lines)
        {
            for (var k = 0; k < l.Length; k++)
            {
                position[l[k]] = k;
            }
        }

        var pages = doc.Pages.Count == 0 ? 1 : doc.Pages.Count;
        var aspect = doc.Pages.ToDictionary(
            p => p.Index,
            p => p.HeightPt > 0 ? p.WidthPt / p.HeightPt : 0.707
        );
        double Aspect(int page) => aspect.GetValueOrDefault(page, 0.707);

        var info = words.Select(w => WordInfo.Of(w.Text)).ToArray();
        var group = words.Select(w => Lexicon.GroupOf(w.Text)).ToArray();

        // Neighbours.
        var left = new int[n];
        var right = new int[n];
        var above = new int[n];
        var below = new int[n];
        Array.Fill(left, -1);
        Array.Fill(right, -1);
        foreach (var l in lines)
        {
            for (var k = 0; k < l.Length; k++)
            {
                left[l[k]] = k > 0 ? l[k - 1] : -1;
                right[l[k]] = k + 1 < l.Length ? l[k + 1] : -1;
            }
        }

        var byPage = Enumerable.Range(0, n).GroupBy(i => words[i].Page).ToList();
        for (var i = 0; i < n; i++)
        {
            above[i] = -1;
            below[i] = -1;
        }

        var knn = new List<int>[n];
        foreach (var pageNodes in byPage)
        {
            var nodes = pageNodes.ToArray();
            var a = Aspect(pageNodes.Key);
            foreach (var i in nodes)
            {
                var bi = words[i].Box;
                var cyi = (bi.Y0 + bi.Y1) / 2;
                var cxi = (bi.X0 + bi.X1) / 2;
                var bestUp = double.MaxValue;
                var bestDown = double.MaxValue;
                var near = new List<(double D, int J)>();
                foreach (var j in nodes)
                {
                    if (j == i)
                    {
                        continue;
                    }

                    var bj = words[j].Box;
                    var cyj = (bj.Y0 + bj.Y1) / 2;
                    var cxj = (bj.X0 + bj.X1) / 2;
                    var dx = (cxj - cxi) * a;
                    var dy = cyj - cyi;
                    near.Add((dx * dx + dy * dy, j));
                    var overlap = Math.Min(bi.X1, bj.X1) - Math.Max(bi.X0, bj.X0);
                    if (overlap <= 0 || lineOf[j] == lineOf[i])
                    {
                        continue;
                    }

                    var tie = Math.Abs(cxj - cxi) * 1e-3;
                    if (dy < -0.25 * bi.Height && -dy + tie < bestUp)
                    {
                        bestUp = -dy + tie;
                        above[i] = j;
                    }
                    else if (dy > 0.25 * bi.Height && dy + tie < bestDown)
                    {
                        bestDown = dy + tie;
                        below[i] = j;
                    }
                }

                knn[i] =
                [
                    .. near.OrderBy(p => p.D).ThenBy(p => p.J).Take(KNearest).Select(p => p.J),
                ];
            }
        }

        // Edges: union of line, vertical and k-NN neighbours, symmetric, sorted.
        var edges = new SortedDictionary<(int, int), int>();
        void Add(int i, int j, int flag)
        {
            if (j < 0 || i == j)
            {
                return;
            }

            edges[(i, j)] = edges.GetValueOrDefault((i, j)) | flag;
            edges[(j, i)] = edges.GetValueOrDefault((j, i)) | flag;
        }

        for (var i = 0; i < n; i++)
        {
            Add(i, left[i], 1);
            Add(i, right[i], 1);
            Add(i, above[i], 2);
            Add(i, below[i], 2);
            foreach (var j in knn[i] ?? [])
            {
                Add(i, j, 4);
            }
        }

        var edgeWidth = EdgeNames.Count;
        var from = new int[edges.Count];
        var to = new int[edges.Count];
        var edgeAttr = new float[edges.Count * edgeWidth];
        var e = 0;
        foreach (var ((i, j), flags) in edges)
        {
            from[e] = i;
            to[e] = j;
            var bi = words[i].Box;
            var bj = words[j].Box;
            var a = Aspect(words[i].Page);
            var dx = ((bj.X0 + bj.X1) / 2 - (bi.X0 + bi.X1) / 2) * a;
            var dy = (bj.Y0 + bj.Y1) / 2 - (bi.Y0 + bi.Y1) / 2;
            var o = e * edgeWidth;
            edgeAttr[o] = (float)dx;
            edgeAttr[o + 1] = (float)dy;
            edgeAttr[o + 2] = (float)Math.Sqrt(dx * dx + dy * dy);
            edgeAttr[o + 3] = lineOf[i] == lineOf[j] ? 1 : 0;
            edgeAttr[o + 4] = (float)Overlap(bi.X0, bi.X1, bj.X0, bj.X1);
            edgeAttr[o + 5] = (float)Overlap(bi.Y0, bi.Y1, bj.Y0, bj.Y1);
            edgeAttr[o + 6] = (flags & 1) != 0 ? 1 : 0;
            edgeAttr[o + 7] = (flags & 2) != 0 ? 1 : 0;
            edgeAttr[o + 8] = (flags & 4) != 0 ? 1 : 0;
            e++;
        }

        var block = BlockCues(words, info, lines, lineOf, above, below, self, Aspect);
        var knownSubtype = subtype is not null && subtype != "unknown";
        var userIssues = knownSubtype && IssuedByUser.Contains(subtype!);
        var userReceives = knownSubtype && !userIssues;

        // Node features.
        var width = NodeNames.Count;
        var dense = new float[n * width];
        var lineAmounts = lines.Select(l => l.Count(k => info[k].Amount)).ToArray();
        var lineKeywords = lines.Select(l => l.Count(k => group[k] != 0)).ToArray();
        var groups = Lexicon.Groups.Count;
        var classIndex = Math.Max(0, IndexOf(Classes, predictedClass));
        for (var i = 0; i < n; i++)
        {
            var w = words[i];
            var b = w.Box;
            var f = new Span<float>(dense, i * width, width);
            var k = 0;
            f[k++] = (float)b.X0;
            f[k++] = (float)b.Y0;
            f[k++] = (float)b.X1;
            f[k++] = (float)b.Y1;
            f[k++] = (float)((b.X0 + b.X1) / 2);
            f[k++] = (float)((b.Y0 + b.Y1) / 2);
            f[k++] = (float)b.Width;
            f[k++] = (float)b.Height;
            f[k++] = pages > 1 ? (float)(w.Page - 1) / (pages - 1) : 0;
            f[k++] = w.Page == 1 ? 1 : 0;
            f[k++] = w.Page == pages ? 1 : 0;
            f[k++] = (float)Math.Log(pages);
            f[k++] = w.Font is { } font ? (float)(font.SizePt / 20) : 0;
            f[k++] = w.Font is { Bold: true } ? 1 : 0;
            f[k++] = w.Source == TextSource.Ocr ? 1 : 0;
            f[k++] = (float)w.Confidence;
            var t = info[i];
            f[k++] = t.Amount ? 1 : 0;
            f[k++] = t.Integer ? 1 : 0;
            f[k++] = t.Decimal ? 1 : 0;
            f[k++] = t.Date ? 1 : 0;
            f[k++] = t.MonthName ? 1 : 0;
            f[k++] = t.Year ? 1 : 0;
            f[k++] = t.Iban ? 1 : 0;
            f[k++] = t.IbanPart ? 1 : 0;
            f[k++] = t.VatId ? 1 : 0;
            f[k++] = t.TaxNumber ? 1 : 0;
            f[k++] = t.Percent ? 1 : 0;
            f[k++] = t.Currency ? 1 : 0;
            f[k++] = t.AlphaShare;
            f[k++] = t.DigitShare;
            f[k++] = t.UpperInitial ? 1 : 0;
            f[k++] = t.AllUpper ? 1 : 0;
            f[k++] = Math.Min(t.Length, 40) / 20f;
            f[k++] = t.Colon ? 1 : 0;
            f[k++] = self[i] == (int)TokenKind.SelfName ? 1 : 0;
            f[k++] = self[i] == (int)TokenKind.SelfIban ? 1 : 0;
            f[k++] = self[i] == (int)TokenKind.SelfTaxId ? 1 : 0;
            var line = lines[lineOf[i]];
            f[k++] = line.Length > 1 ? (float)position[i] / (line.Length - 1) : 0;
            f[k++] = position[i] == 0 ? 1 : 0;
            f[k++] = position[i] == line.Length - 1 ? 1 : 0;
            f[k++] = Math.Min(line.Length, 40) / 20f;
            f[k++] = Math.Min(lineAmounts[lineOf[i]], 10) / 5f;
            f[k++] = Math.Min(lineKeywords[lineOf[i]], 10) / 5f;
            var l0 = lineOf[i];
            f[k++] = block.MaxHeight[w.Page] > 0 ? (float)(b.Height / block.MaxHeight[w.Page]) : 0;
            f[k++] =
                block.MedianHeight[w.Page] > 0
                    ? (float)Math.Min(3, b.Height / block.MedianHeight[w.Page]) / 3
                    : 0;
            f[k++] = Math.Min(block.LineIndex[l0], 30) / 30f;
            var s0 = block.SegmentOf[i];
            f[k++] = block.Alpha[s0];
            f[k++] = block.Address[s0] ? 1 : 0;
            f[k++] = block.AddressBelow[s0];
            f[k++] = block.AddressAbove[s0];
            f[k++] = block.Legal[s0] ? 1 : 0;
            f[k++] = block.SelfBlock[s0] ? 1 : 0;
            f[k++] = block.BlockFirst[s0] ? 1 : 0;
            f[k++] = block.SignatureBelow[s0];
            f[k++] = block.ContactBelow[s0];
            f[k++] = block.SelfPages.Contains(w.Page) && !block.SelfBlock[s0] ? 1 : 0;
            f[k++] = userIssues ? 1 : 0;
            f[k++] = userReceives ? 1 : 0;
            f[k + group[i]] = 1;
            k += groups;
            var leftLabel = 0;
            for (var j = left[i]; j >= 0; j = left[j])
            {
                if (group[j] != 0)
                {
                    leftLabel = group[j];
                    break;
                }
            }

            f[k + leftLabel] = 1;
            k += groups;
            var aboveLabel = 0;
            var steps = 0;
            for (var j = above[i]; j >= 0 && steps < 3; j = above[j], steps++)
            {
                if (group[j] != 0)
                {
                    aboveLabel = group[j];
                    break;
                }
            }

            f[k + aboveLabel] = 1;
            k += groups;
            var header = 0;
            steps = 0;
            for (var j = above[i]; j >= 0 && steps < 60; j = above[j], steps++)
            {
                if (group[j] != 0 && !info[j].Amount)
                {
                    header = group[j];
                    break;
                }
            }

            f[k + header] = 1;
            k += groups;
            foreach (var j in (int[])[left[i], right[i], above[i], below[i]])
            {
                if (j < 0)
                {
                    k += NeighbourFeatures.Length;
                    continue;
                }

                var bj = words[j].Box;
                f[k++] = 1;
                f[k++] = info[j].Amount ? 1 : 0;
                f[k++] = info[j].Date ? 1 : 0;
                f[k++] = info[j].Integer ? 1 : 0;
                f[k++] = info[j].AlphaShare;
                f[k++] = (float)
                    Math.Min(
                        1,
                        Math.Max(
                            Math.Max(bj.X0 - b.X1, b.X0 - bj.X1),
                            Math.Max(bj.Y0 - b.Y1, b.Y0 - bj.Y1)
                        )
                    );
            }

            f[k + classIndex] = 1;
            k += Classes.Count;
            if (k != width)
            {
                throw new InvalidOperationException($"Node feature count {k} != {width}");
            }
        }

        return new WordGraph
        {
            Words = words,
            Dense = dense,
            WordKeys = [.. words.Select(w => WordKey(w.Text))],
            ShapeKeys = [.. words.Select(w => Shape(w.Text))],
            EdgeFrom = from,
            EdgeTo = to,
            EdgeAttr = edgeAttr,
            LineOf = lineOf,
            PositionInLine = position,
            Lines = lines,
            RowY = rowY,
        };
    }

    /// <summary>Block cues: per visual line (its rank) and per column segment of a line.</summary>
    private sealed record Blocks(
        Dictionary<int, double> MaxHeight,
        Dictionary<int, double> MedianHeight,
        int[] LineIndex,
        int[] SegmentOf,
        float[] Alpha,
        bool[] Address,
        float[] AddressBelow,
        float[] AddressAbove,
        bool[] Legal,
        bool[] SelfBlock,
        bool[] BlockFirst,
        float[] SignatureBelow,
        float[] ContactBelow,
        HashSet<int> SelfPages
    );

    /// <summary>How many segments down contact details of an issuer's block are looked for.</summary>
    private const int ContactReach = 6;

    /// <summary>How many segments up or down address and self cues are looked for.</summary>
    private const int BlockReach = 3;

    /// <summary>A horizontal gap wider than this many word heights starts a new column segment.</summary>
    private const double SegmentGap = 2.5;

    /// <summary>
    /// Cues of the block a word belongs to. A visual line can hold several blocks side by side
    /// (a sidebar and the recipient, an issuer and the invoice title), so lines are cut into
    /// segments at wide gaps, and segments are linked to the nearest segments above and below
    /// through the words' vertical neighbours.
    /// </summary>
    private static Blocks BlockCues(
        List<IngestedWord> words,
        WordInfo[] info,
        List<int[]> lines,
        int[] lineOf,
        int[] above,
        int[] below,
        int[] self,
        Func<int, double> aspect
    )
    {
        var maxHeight = new Dictionary<int, double>();
        var medianHeight = new Dictionary<int, double>();
        foreach (var g in Enumerable.Range(0, words.Count).GroupBy(i => words[i].Page))
        {
            var heights = g.Select(i => words[i].Box.Height).Order().ToList();
            maxHeight[g.Key] = heights[^1];
            medianHeight[g.Key] = heights[heights.Count / 2];
        }

        var lineIndex = new int[lines.Count];
        int? page = null;
        var index = 0;
        var segments = new List<int[]>();
        var segmentOf = new int[words.Count];
        for (var l = 0; l < lines.Count; l++)
        {
            var line = lines[l];
            var p = words[line[0]].Page;
            index = p == page ? index + 1 : 0;
            page = p;
            lineIndex[l] = index;
            var current = new List<int> { line[0] };
            for (var k = 1; k < line.Length; k++)
            {
                var a = words[line[k - 1]].Box;
                var b = words[line[k]].Box;
                // Boxes are relative to the page: widths times the aspect compare with heights.
                if ((b.X0 - a.X1) * aspect(p) > SegmentGap * Math.Max(a.Height, b.Height))
                {
                    segments.Add([.. current]);
                    current.Clear();
                }

                current.Add(line[k]);
            }

            segments.Add([.. current]);
        }

        for (var sg = 0; sg < segments.Count; sg++)
        {
            foreach (var i in segments[sg])
            {
                segmentOf[i] = sg;
            }
        }

        var count = segments.Count;
        var alpha = new float[count];
        var address = new bool[count];
        var legal = new bool[count];
        var selfSegment = new bool[count];
        var signature = new bool[count];
        var contact = new bool[count];
        var signatureGroup = Lexicon.Index("signature");
        var up = new int[count];
        var down = new int[count];
        for (var sg = 0; sg < count; sg++)
        {
            var seg = segments[sg];
            alpha[sg] = (float)seg.Count(k => info[k].AlphaShare >= 0.6) / seg.Length;
            address[sg] = IsAddressLine(seg.Select(k => words[k].Text).ToArray());
            legal[sg] = seg.Any(k => IsLegalForm(words[k].Text));
            selfSegment[sg] = seg.Any(k => self[k] == (int)TokenKind.SelfName);
            signature[sg] = seg.Any(k => Lexicon.GroupOf(words[k].Text) == signatureGroup);
            contact[sg] = seg.Any(k => IsContact(words[k].Text, info[k]));
            // The nearest segments above and below: the lowest line above, the highest below.
            var ups = seg.Select(k => above[k]).Where(j => j >= 0).ToList();
            up[sg] = ups.Count > 0 ? segmentOf[ups.MaxBy(j => lineOf[j])] : -1;
            var downs = seg.Select(k => below[k]).Where(j => j >= 0).ToList();
            down[sg] = downs.Count > 0 ? segmentOf[downs.MinBy(j => lineOf[j])] : -1;
        }

        var addressBelow = new float[count];
        var addressAbove = new float[count];
        var selfBlock = new bool[count];
        var first = new bool[count];
        var signatureBelow = new float[count];
        var contactBelow = new float[count];
        for (var sg = 0; sg < count; sg++)
        {
            selfBlock[sg] = selfSegment[sg];
            for (int j = down[sg], step = 1; j >= 0 && step <= ContactReach; j = down[j], step++)
            {
                if (contact[j])
                {
                    contactBelow[sg] = 1 - ((step - 1) / (float)ContactReach);
                    break;
                }
            }
            for (int j = down[sg], step = 1; j >= 0 && step <= 2; j = down[j], step++)
            {
                if (signature[j])
                {
                    signatureBelow[sg] = step == 1 ? 1 : 0.5f;
                    break;
                }
            }

            for (int j = down[sg], step = 1; j >= 0 && step <= BlockReach; j = down[j], step++)
            {
                if (address[j] && addressBelow[sg] == 0)
                {
                    addressBelow[sg] = 1 - ((step - 1) / (float)BlockReach);
                }

                selfBlock[sg] |= selfSegment[j];
            }

            for (int j = up[sg], step = 1; j >= 0 && step <= BlockReach; j = up[j], step++)
            {
                if (address[j] && addressAbove[sg] == 0)
                {
                    addressAbove[sg] = 1 - ((step - 1) / (float)BlockReach);
                }

                selfBlock[sg] |= selfSegment[j];
            }

            // First line of a block: nothing in its column within two line heights above.
            var seg = segments[sg];
            var height = seg.Max(k => words[k].Box.Height);
            first[sg] =
                up[sg] < 0
                || segments[up[sg]].Max(k => words[k].Box.Y1)
                    < seg.Min(k => words[k].Box.Y0) - (2 * height);
        }

        return new Blocks(
            maxHeight,
            medianHeight,
            lineIndex,
            segmentOf,
            alpha,
            address,
            addressBelow,
            addressAbove,
            legal,
            selfBlock,
            first,
            signatureBelow,
            contactBelow,
            [
                .. Enumerable
                    .Range(0, count)
                    .Where(sg => selfSegment[sg])
                    .Select(sg => words[segments[sg][0]].Page),
            ]
        );
    }

    /// <summary>
    /// Contact details an issuer prints under its address: e-mail, web address, phone, VAT ID,
    /// tax number or IBAN.
    /// </summary>
    private static bool IsContact(string text, WordInfo info)
    {
        if (info.VatId || info.TaxNumber || info.Iban)
        {
            return true;
        }

        var f = TextNormalizer.Fold(text).TrimEnd(':', '.', ',');
        return f.Contains('@', StringComparison.Ordinal)
            || f.StartsWith("www", StringComparison.Ordinal)
            || f.StartsWith("http", StringComparison.Ordinal)
            || f is "tel" or "telefon" or "fon" or "phone" or "fax" or "e-mail" or "email" or "web"
            || (f.StartsWith('+') && f.Skip(1).All(char.IsAsciiDigit) && f.Length > 3);
    }

    private static readonly string[] StreetSuffixes =
    [
        "str",
        "straße",
        "strasse",
        "weg",
        "platz",
        "allee",
        "gasse",
        "ring",
        "damm",
        "ufer",
        "chaussee",
        "markt",
        "steig",
        "street",
        "st",
        "road",
        "rd",
        "avenue",
        "ave",
        "lane",
    ];

    /// <summary>
    /// A street with a house number, or a postcode followed by a place name (German 5-digit,
    /// Austrian and Swiss 4-digit, optional country prefix such as "D-").
    /// </summary>
    public static bool IsAddressLine(IReadOnlyList<string> texts)
    {
        for (var k = 0; k < texts.Count; k++)
        {
            var t = texts[k].Trim().TrimEnd(',');
            var core = t.Length > 2 && t[1] == '-' && char.IsAsciiLetterUpper(t[0]) ? t[2..] : t;
            var next = k + 1 < texts.Count ? texts[k + 1].Trim() : "";
            if (
                core.Length is 4 or 5
                && core.All(char.IsAsciiDigit)
                && next.Length > 1
                && char.IsUpper(next[0])
                // A place name, not a unit or currency code such as "EUR".
                && (next.Any(char.IsLower) || next.Count(char.IsLetter) >= 4)
            )
            {
                return true;
            }

            var fold = TextNormalizer.Fold(t).TrimEnd('.');
            var houseNumber =
                next.Length is > 0 and <= 5
                && char.IsAsciiDigit(next[0])
                && next.Count(char.IsAsciiDigit) <= 4;
            if (
                houseNumber
                && StreetSuffixes.Any(s =>
                    fold.EndsWith(s, StringComparison.Ordinal)
                    && (fold.Length > s.Length + 2 || fold == s)
                )
            )
            {
                return true;
            }
        }

        return false;
    }

    private static readonly HashSet<string> LegalForms = new(StringComparer.Ordinal)
    {
        "gmbh",
        "mbh",
        "ug",
        "ag",
        "kg",
        "ohg",
        "gbr",
        "e.k",
        "e.v",
        "ev",
        "partg",
        "kgaa",
        "ltd",
        "inc",
        "llc",
        "plc",
        "corp",
        "s.a",
        "sarl",
        "b.v",
    };

    /// <summary>A legal form such as GmbH, e.K. or Ltd.</summary>
    public static bool IsLegalForm(string text)
    {
        var f = TextNormalizer.Fold(text).Trim('(', ')', ',', '&').TrimEnd('.');
        return f.Length > 0 && LegalForms.Contains(f);
    }

    /// <summary>The vocabulary key of a word: folded, digits masked.</summary>
    public static string WordKey(string text) =>
        TextNormalizer.MaskDigits(TextNormalizer.Fold(text));

    /// <summary>The shape of a word: letters as A/a, digits as 0, runs cut to two.</summary>
    public static string Shape(string text)
    {
        var sb = new StringBuilder();
        var run = 0;
        var last = '\0';
        foreach (var ch in text)
        {
            var c =
                char.IsUpper(ch) ? 'A'
                : char.IsLetter(ch) ? 'a'
                : char.IsDigit(ch) ? '0'
                : ch;
            run = c == last ? run + 1 : 1;
            last = c;
            if (run <= 2)
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static double Overlap(double a0, double a1, double b0, double b1)
    {
        var o = Math.Min(a1, b1) - Math.Max(a0, b0);
        var m = Math.Min(a1 - a0, b1 - b0);
        return o <= 0 || m <= 0 ? 0 : Math.Min(1, o / m);
    }

    private static int IndexOf(IReadOnlyList<string> list, string value)
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] == value)
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>Value-type flags of one word.</summary>
internal readonly record struct WordInfo(
    bool Amount,
    bool Integer,
    bool Decimal,
    bool Date,
    bool MonthName,
    bool Year,
    bool Iban,
    bool IbanPart,
    bool VatId,
    bool TaxNumber,
    bool Percent,
    bool Currency,
    float AlphaShare,
    float DigitShare,
    bool UpperInitial,
    bool AllUpper,
    int Length,
    bool Colon
)
{
    private static readonly HashSet<string> Months = new(StringComparer.Ordinal)
    {
        "januar",
        "februar",
        "märz",
        "april",
        "mai",
        "juni",
        "juli",
        "august",
        "september",
        "oktober",
        "november",
        "dezember",
        "january",
        "february",
        "march",
        "may",
        "june",
        "july",
        "october",
        "december",
        "jan",
        "feb",
        "mar",
        "apr",
        "jun",
        "jul",
        "aug",
        "sep",
        "oct",
        "nov",
        "dec",
    };

    public static WordInfo Of(string text)
    {
        var t = text.Trim();
        var letters = t.Count(char.IsLetter);
        var digits = t.Count(char.IsDigit);
        var len = Math.Max(1, t.Length);
        var core = t.TrimEnd(':', ',', ';');
        var isInteger = core.Length > 0 && core.All(char.IsAsciiDigit);
        var amount =
            digits > 0
            && ValueParsers.Amount(core, Schema.Currency.Eur) is not null
            && HasDecimals(core);
        var year =
            isInteger
            && core.Length == 4
            && int.TryParse(core, out var y)
            && y is >= 1990 and <= 2100;
        var fold = TextNormalizer.Fold(core).TrimEnd('.');
        return new WordInfo(
            Amount: amount,
            Integer: isInteger,
            Decimal: digits > 0 && ValueParsers.Number(core) is { } d && d != decimal.Truncate(d),
            Date: digits > 0 && ValueParsers.Dates(core).Count > 0,
            MonthName: Months.Contains(fold),
            Year: year,
            Iban: ValueParsers.IbanOf(core) is not null,
            IbanPart: IsIbanPart(core),
            VatId: letters > 0 && digits > 0 && ValueParsers.VatIdOf(core) is not null,
            TaxNumber: ValueParsers.TaxNumberOf(core) is not null,
            Percent: t.Contains('%'),
            Currency: ValueParsers.CurrencyOf(t) is not null,
            AlphaShare: (float)letters / len,
            DigitShare: (float)digits / len,
            UpperInitial: t.Length > 0 && char.IsUpper(t[0]),
            AllUpper: letters > 1 && t.Where(char.IsLetter).All(char.IsUpper),
            Length: t.Length,
            Colon: t.EndsWith(':')
        );
    }

    private static bool HasDecimals(string s)
    {
        var i = Math.Max(s.LastIndexOf(','), s.LastIndexOf('.'));
        if (i < 0)
        {
            return false;
        }

        var after = 0;
        for (var k = i + 1; k < s.Length && char.IsAsciiDigit(s[k]); k++)
        {
            after++;
        }

        return after == 2;
    }

    private static bool IsIbanPart(string s) =>
        s.Length is >= 2 and <= 4 && s.All(char.IsAsciiLetterOrDigit) && s.Any(char.IsAsciiDigit)
        || s.Length == 4 && char.IsAsciiLetterUpper(s[0]) && char.IsAsciiLetterUpper(s[1]);
}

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

    public static WordGraph Build(IngestedDocument doc, UserProfile? profile, string predictedClass)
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

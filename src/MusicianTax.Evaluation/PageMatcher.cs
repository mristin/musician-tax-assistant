using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>A predicted word, as any engine reports it.</summary>
public sealed record PredictedWord(string Text, BBox Box, double Confidence);

/// <summary>Visibility buckets of ground-truth tokens in the metrics (EVALUATION.md).</summary>
public enum Bucket
{
    Visible,
    PartiallyClipped,
    Degraded,
    Clipped,
}

/// <summary>Counts of one bucket. All fields add up over pages, documents and strata.</summary>
public sealed class BucketCounts
{
    /// <summary>Characters of the ground truth (without whitespace).</summary>
    public long Chars { get; set; }

    public long CharEdits { get; set; }

    public long Words { get; set; }

    public long WordEdits { get; set; }

    /// <summary>Tokens of this bucket.</summary>
    public long Tokens { get; set; }

    /// <summary>Tokens with a one-to-one predicted word of IoU ≥ 0.5.</summary>
    public long BoxHits { get; set; }

    /// <summary>Tokens whose one-to-one predicted word has exactly the same text.</summary>
    public long ExactWords { get; set; }

    public void Add(BucketCounts o)
    {
        Chars += o.Chars;
        CharEdits += o.CharEdits;
        Words += o.Words;
        WordEdits += o.WordEdits;
        Tokens += o.Tokens;
        BoxHits += o.BoxHits;
        ExactWords += o.ExactWords;
    }
}

/// <summary>The counts of one page or of an aggregate.</summary>
public sealed class PageCounts
{
    public Dictionary<Bucket, BucketCounts> Buckets { get; } =
        Enum.GetValues<Bucket>().ToDictionary(b => b, _ => new BucketCounts());

    /// <summary>Characters of predicted words that match no token (counted as edits of the visible bucket).</summary>
    public long InsertedChars { get; set; }

    public long InsertedWords { get; set; }

    public long PredictedWords { get; set; }

    /// <summary>Ground-truth tokens left out because they are decorative rules (<see cref="PageMatcher.IsRule"/>).</summary>
    public long RuleTokens { get; set; }

    public void Add(PageCounts o)
    {
        RuleTokens += o.RuleTokens;
        foreach (var (b, c) in o.Buckets)
        {
            Buckets[b].Add(c);
        }

        InsertedChars += o.InsertedChars;
        InsertedWords += o.InsertedWords;
        PredictedWords += o.PredictedWords;
    }
}

/// <summary>
/// Scores the words of one page against the ground-truth tokens (DESIGN.md §7.3.8).
/// Tokens and words whose boxes overlap substantially are joined into connected groups,
/// so a word that spans two tokens, or two words in one token, are not punished twice.
/// Inside a group, the texts are concatenated in reading order and compared.
/// </summary>
public static class PageMatcher
{
    /// <summary>Two boxes are linked if their overlap covers at least this share of the smaller one.</summary>
    public const double LinkOverlap = 0.5;

    /// <summary>A one-to-one match for box recall needs this IoU.</summary>
    public const double BoxIoU = 0.5;

    public static Bucket BucketOf(Visibility v) =>
        v switch
        {
            Visibility.Visible => Bucket.Visible,
            Visibility.PartiallyClipped => Bucket.PartiallyClipped,
            Visibility.Degraded => Bucket.Degraded,
            _ => Bucket.Clipped,
        };

    /// <summary>
    /// Whether a text is a decorative rule (<c>-----</c>, <c>=====</c>): at least three
    /// characters, all of them dashes, equals signs, underscores, asterisks, tildes or dots.
    /// Rules are layout, not text; OCR engines do not report them, so they are left out of
    /// the scores on both sides and only counted.
    /// </summary>
    public static bool IsRule(string text) =>
        text.Length >= 3
        && text.All(c => c is '-' or '=' or '_' or '*' or '~' or '.' or '·' or '–' or '—');

    public static PageCounts Score(
        IReadOnlyList<TokenAnnotation> allTokens,
        IReadOnlyList<PredictedWord> allWords
    )
    {
        var tokens = allTokens.Where(t => !IsRule(t.Text)).ToList();
        var words = allWords.Where(w => !IsRule(w.Text)).ToList();
        var counts = new PageCounts
        {
            PredictedWords = words.Count,
            RuleTokens = allTokens.Count - tokens.Count,
        };
        var n = tokens.Count;
        var parent = Enumerable.Range(0, n + words.Count).ToArray();
        int Find(int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }

            return i;
        }

        for (var t = 0; t < n; t++)
        {
            for (var w = 0; w < words.Count; w++)
            {
                if (Linked(tokens[t].Box, words[w].Box))
                {
                    var a = Find(t);
                    var b = Find(n + w);
                    if (a != b)
                    {
                        parent[a] = b;
                    }
                }
            }
        }

        var groups = new Dictionary<int, (List<int> Tokens, List<int> Words)>();
        for (var i = 0; i < n + words.Count; i++)
        {
            var root = Find(i);
            if (!groups.TryGetValue(root, out var g))
            {
                g = ([], []);
                groups[root] = g;
            }

            if (i < n)
            {
                g.Tokens.Add(i);
            }
            else
            {
                g.Words.Add(i - n);
            }
        }

        foreach (var (groupTokens, groupWords) in groups.Values)
        {
            var predicted = Ordered(groupWords.Select(w => (words[w].Text, words[w].Box)));
            if (groupTokens.Count == 0)
            {
                var chars = predicted.Sum(p => NoSpace(p).Length);
                counts.InsertedChars += chars;
                counts.InsertedWords += predicted.Count;
                counts.Buckets[Bucket.Visible].CharEdits += chars;
                counts.Buckets[Bucket.Visible].WordEdits += predicted.Count;
                continue;
            }

            // A group belongs to its worst bucket: a word that covers a degraded token is not judged as visible text.
            var bucket = groupTokens.Select(t => BucketOf(tokens[t].Visibility)).Max();
            var truth = Ordered(groupTokens.Select(t => (tokens[t].Text, tokens[t].Box)));
            var c = counts.Buckets[bucket];
            var truthText = string.Concat(truth.Select(NoSpace));
            c.Chars += truthText.Length;
            c.CharEdits += TextMetrics.Levenshtein(
                truthText,
                string.Concat(predicted.Select(NoSpace))
            );
            c.Words += truth.Count;
            c.WordEdits += TextMetrics.WordDistance(truth, predicted);
        }

        // Box recall and exact words: one-to-one, greedy by IoU.
        var pairs = new List<(double IoU, int T, int W)>();
        for (var t = 0; t < n; t++)
        {
            for (var w = 0; w < words.Count; w++)
            {
                var iou = tokens[t].Box.IoU(words[w].Box);
                if (iou > 0)
                {
                    pairs.Add((iou, t, w));
                }
            }
        }

        var usedT = new bool[n];
        var usedW = new bool[words.Count];
        foreach (
            var (iou, t, w) in pairs.OrderByDescending(p => p.IoU).ThenBy(p => p.T).ThenBy(p => p.W)
        )
        {
            if (usedT[t] || usedW[w])
            {
                continue;
            }

            usedT[t] = true;
            usedW[w] = true;
            if (iou >= BoxIoU)
            {
                var c = counts.Buckets[BucketOf(tokens[t].Visibility)];
                c.BoxHits++;
                if (tokens[t].Text == words[w].Text)
                {
                    c.ExactWords++;
                }
            }
        }

        foreach (var t in tokens)
        {
            counts.Buckets[BucketOf(t.Visibility)].Tokens++;
        }

        return counts;
    }

    private static bool Linked(BBox a, BBox b)
    {
        var i = a.Intersect(b);
        if (i.X1 <= i.X0 || i.Y1 <= i.Y0)
        {
            return false;
        }

        var smaller = Math.Min(a.Area, b.Area);
        return smaller > 0 && i.Area >= LinkOverlap * smaller;
    }

    /// <summary>Texts in reading order: by line (vertical centre within half a median height), then left to right.</summary>
    private static List<string> Ordered(IEnumerable<(string Text, BBox Box)> items)
    {
        var list = items.ToList();
        if (list.Count <= 1)
        {
            return [.. list.Select(i => i.Text)];
        }

        var heights = list.Select(i => i.Box.Height).Order().ToList();
        var h = Math.Max(heights[heights.Count / 2], 1e-6);
        return
        [
            .. list.OrderBy(i => Math.Round((i.Box.Y0 + i.Box.Y1) / 2 / h))
                .ThenBy(i => i.Box.X0)
                .Select(i => i.Text),
        ];
    }

    private static string NoSpace(string s) => string.Concat(s.Where(c => !char.IsWhiteSpace(c)));
}

namespace MusicianTax.Evaluation;

/// <summary>Precision and recall of one label.</summary>
public sealed record LabelMetrics(
    int Support,
    int Predicted,
    int Correct,
    double? Precision,
    double? Recall,
    double? F1
);

/// <summary>Metrics of one head on a set of documents.</summary>
public sealed record HeadMetrics
{
    public required int Documents { get; init; }

    public required double? Accuracy { get; init; }

    /// <summary>Macro-F1 over the labels that occur in the truth.</summary>
    public required double? MacroF1 { get; init; }

    /// <summary>95 % bootstrap interval of the accuracy (resampling worlds).</summary>
    public IReadOnlyList<double>? AccuracyInterval { get; init; }

    public IReadOnlyList<double>? MacroF1Interval { get; init; }

    public IReadOnlyDictionary<string, LabelMetrics>? Labels { get; init; }

    /// <summary>Truth → prediction → count.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>>? Confusion { get; init; }
}

/// <summary>Accuracy, macro-F1, per-label metrics and bootstrap intervals.</summary>
public static class ClassificationMetrics
{
    public static HeadMetrics Compute(
        IReadOnlyList<(string Truth, string Predicted, string World)> rows,
        bool details,
        int resamples = 1000
    )
    {
        if (rows.Count == 0)
        {
            return new HeadMetrics
            {
                Documents = 0,
                Accuracy = null,
                MacroF1 = null,
            };
        }

        var (acc, f1) = Score(rows);
        IReadOnlyList<double>? accInterval = null;
        IReadOnlyList<double>? f1Interval = null;
        if (details && resamples > 0)
        {
            (accInterval, f1Interval) = Bootstrap(rows, resamples);
        }

        return new HeadMetrics
        {
            Documents = rows.Count,
            Accuracy = acc,
            MacroF1 = f1,
            AccuracyInterval = accInterval,
            MacroF1Interval = f1Interval,
            Labels = details ? PerLabel(rows) : null,
            Confusion = details ? Confusion(rows) : null,
        };
    }

    internal static (double Accuracy, double MacroF1) Score(
        IReadOnlyList<(string Truth, string Predicted, string World)> rows
    )
    {
        var correct = rows.Count(r => r.Truth == r.Predicted);
        var labels = PerLabel(rows);
        var f1 = labels
            .Values.Where(l => l.Support > 0)
            .Select(l => l.F1 ?? 0)
            .DefaultIfEmpty(0)
            .Average();
        return ((double)correct / rows.Count, f1);
    }

    private static SortedDictionary<string, LabelMetrics> PerLabel(
        IReadOnlyList<(string Truth, string Predicted, string World)> rows
    )
    {
        var labels = rows.Select(r => r.Truth)
            .Concat(rows.Select(r => r.Predicted))
            .Distinct()
            .Order(StringComparer.Ordinal);
        var result = new SortedDictionary<string, LabelMetrics>(StringComparer.Ordinal);
        foreach (var l in labels)
        {
            var support = rows.Count(r => r.Truth == l);
            var predicted = rows.Count(r => r.Predicted == l);
            var correct = rows.Count(r => r.Truth == l && r.Predicted == l);
            double? p = predicted == 0 ? null : (double)correct / predicted;
            double? rc = support == 0 ? null : (double)correct / support;
            double? f =
                support == 0
                    ? null
                    : (p is { } pp && rc is { } rr && pp + rr > 0 ? 2 * pp * rr / (pp + rr) : 0);
            result[l] = new LabelMetrics(support, predicted, correct, p, rc, f);
        }

        return result;
    }

    private static SortedDictionary<string, IReadOnlyDictionary<string, int>> Confusion(
        IReadOnlyList<(string Truth, string Predicted, string World)> rows
    ) =>
        new(
            rows.GroupBy(r => r.Truth)
                .ToDictionary(
                    g => g.Key,
                    g =>
                        (IReadOnlyDictionary<string, int>)
                            new SortedDictionary<string, int>(
                                g.GroupBy(r => r.Predicted)
                                    .ToDictionary(x => x.Key, x => x.Count()),
                                StringComparer.Ordinal
                            )
                ),
            StringComparer.Ordinal
        );

    /// <summary>Percentile bootstrap over worlds: documents of one world are correlated (EVALUATION.md).</summary>
    private static (double[] Accuracy, double[] MacroF1) Bootstrap(
        IReadOnlyList<(string Truth, string Predicted, string World)> rows,
        int resamples
    )
    {
        var byWorld = rows.GroupBy(r => r.World)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => g.ToList())
            .ToList();
        var accs = new double[resamples];
        var f1s = new double[resamples];
        var state = 0x9E3779B97F4A7C15UL;
        for (var b = 0; b < resamples; b++)
        {
            var sample = new List<(string, string, string)>(rows.Count);
            for (var i = 0; i < byWorld.Count; i++)
            {
                sample.AddRange(byWorld[(int)(SplitMix(ref state) % (ulong)byWorld.Count)]);
            }

            (accs[b], f1s[b]) = Score(sample);
        }

        return (Interval(accs), Interval(f1s));
    }

    private static double[] Interval(double[] values)
    {
        Array.Sort(values);
        return [Math.Round(Quantile(values, 0.025), 5), Math.Round(Quantile(values, 0.975), 5)];
    }

    internal static double Quantile(double[] sorted, double q)
    {
        var pos = q * (sorted.Length - 1);
        var lo = (int)Math.Floor(pos);
        var hi = Math.Min(sorted.Length - 1, lo + 1);
        return sorted[lo] + ((pos - lo) * (sorted[hi] - sorted[lo]));
    }

    internal static ulong SplitMix(ref ulong state)
    {
        var z = state += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Area under the ROC curve: probability that a positive scores above a negative (ties count half).</summary>
    public static double? Auroc(IReadOnlyList<(double Score, bool Positive)> rows)
    {
        var pos = rows.Where(r => r.Positive).Select(r => r.Score).ToArray();
        var neg = rows.Where(r => !r.Positive).Select(r => r.Score).Order().ToArray();
        if (pos.Length == 0 || neg.Length == 0)
        {
            return null;
        }

        double sum = 0;
        foreach (var p in pos)
        {
            var below = LowerBound(neg, p);
            var equal = LowerBound(neg, Math.BitIncrement(p)) - below;
            sum += below + (0.5 * equal);
        }

        return sum / ((double)pos.Length * neg.Length);
    }

    private static int LowerBound(double[] sorted, double value)
    {
        int lo = 0,
            hi = sorted.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (sorted[mid] < value)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }

        return lo;
    }
}

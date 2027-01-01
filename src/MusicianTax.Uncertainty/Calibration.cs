using MusicianTax.Schema;

namespace MusicianTax.Uncertainty;

/// <summary>A monotone step function from a raw score to a probability (pool-adjacent-violators).</summary>
/// <param name="Thresholds">Upper score bound of each step, ascending.</param>
/// <param name="Values">Probability of each step, non-decreasing.</param>
public sealed record Isotonic(IReadOnlyList<double> Thresholds, IReadOnlyList<double> Values)
{
    public double Apply(double score)
    {
        if (Values.Count == 0)
        {
            return score;
        }

        var lo = 0;
        var hi = Thresholds.Count - 1;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (score <= Thresholds[mid])
            {
                hi = mid;
            }
            else
            {
                lo = mid + 1;
            }
        }

        return Values[lo];
    }

    public static Isotonic Fit(IEnumerable<(double Score, bool Correct)> samples)
    {
        var sorted = samples.OrderBy(s => s.Score).ToList();
        var blocks = new List<(double Max, double Sum, int Count)>();
        foreach (var (score, correct) in sorted)
        {
            blocks.Add((score, correct ? 1 : 0, 1));
            while (
                blocks.Count > 1
                && blocks[^2].Sum / blocks[^2].Count > blocks[^1].Sum / blocks[^1].Count
            )
            {
                var (a, b) = (blocks[^2], blocks[^1]);
                blocks.RemoveRange(blocks.Count - 2, 2);
                blocks.Add((b.Max, a.Sum + b.Sum, a.Count + b.Count));
            }
        }

        // Equal scores belong to one step.
        var merged = new List<(double Max, double Sum, int Count)>();
        foreach (var b in blocks)
        {
            if (merged.Count > 0 && merged[^1].Max == b.Max)
            {
                merged[^1] = (b.Max, merged[^1].Sum + b.Sum, merged[^1].Count + b.Count);
            }
            else
            {
                merged.Add(b);
            }
        }

        if (merged.Count > 0)
        {
            merged[^1] = (double.MaxValue, merged[^1].Sum, merged[^1].Count);
        }

        return new Isotonic(
            [.. merged.Select(b => b.Max)],
            [.. merged.Select(b => Math.Round(b.Sum / b.Count, 6))]
        );
    }
}

/// <summary>Split conformal prediction sets for one classification head (DESIGN.md §7.9.1).</summary>
/// <param name="Head">class, subtype or purpose.</param>
/// <param name="Alpha">Allowed miscoverage (0.1: sets contain the truth for at least 90 %).</param>
/// <param name="Quantile">Labels whose score is within this of the best score form the set.</param>
/// <param name="Calibration">Number of calibration documents.</param>
public sealed record ConformalHead(string Head, double Alpha, double Quantile, int Calibration)
{
    /// <summary>Nonconformity of a label: the best score minus the label's score (0 for the best label).</summary>
    public static double Nonconformity(IReadOnlyList<ScoredValue> scores, string label)
    {
        var best = scores.Max(s => s.Score);
        var mine = scores.FirstOrDefault(s => s.Value == label)?.Score ?? double.NegativeInfinity;
        return best - mine;
    }

    public IReadOnlyList<string> Set(IReadOnlyList<ScoredValue> scores)
    {
        var best = scores.Max(s => s.Score);
        return
        [
            .. scores
                .Where(s => best - s.Score <= Quantile)
                .OrderByDescending(s => s.Score)
                .Select(s => s.Value),
        ];
    }

    /// <summary>The ⌈(n + 1)(1 − α)⌉-th smallest nonconformity (finite-sample valid).</summary>
    public static ConformalHead Fit(string head, double alpha, IReadOnlyList<double> nonconformity)
    {
        var sorted = nonconformity.Order().ToList();
        var n = sorted.Count;
        var k = (int)Math.Ceiling((n + 1) * (1 - alpha));
        var q = k > n ? double.PositiveInfinity : sorted[Math.Max(0, k - 1)];
        return new ConformalHead(head, alpha, double.IsInfinity(q) ? 1e9 : Math.Round(q, 9), n);
    }
}

/// <summary>Calibration of one release of the classifier and extractor (DESIGN.md §7.9).</summary>
public sealed record CalibrationModel
{
    public string SchemaVersion { get; init; } = SchemaVersions.Calibration;

    public required string ClassifierVersion { get; init; }

    public required string ExtractorVersion { get; init; }

    public required string Dataset { get; init; }

    public required IReadOnlyList<ConformalHead> Conformal { get; init; }

    /// <summary>Raw score of a present header value → probability that it is correct.</summary>
    public required Isotonic Fields { get; init; }

    /// <summary>Present values with a calibrated probability at least this may skip review.</summary>
    public required double AcceptThreshold { get; init; }

    /// <summary>The precision the threshold was chosen for (on calibration).</summary>
    public required double TargetPrecision { get; init; }

    public required int CalibrationDocuments { get; init; }

    public required int CalibrationValues { get; init; }

    public ConformalHead? Head(string head, double alpha) =>
        Conformal.FirstOrDefault(c => c.Head == head && Math.Abs(c.Alpha - alpha) < 1e-9);
}

/// <summary>Review priority of a document (DESIGN.md §7.9.3).</summary>
public static class ReviewPriority
{
    /// <summary>
    /// Probability that at least one present header value is wrong (independence assumed),
    /// raised to 1 by a constraint conflict or an ambiguous or illegible field (<paramref name="conflict"/>),
    /// an out-of-scope flag or a class set of more than one label.
    /// </summary>
    public static double Risk(
        IEnumerable<double> calibrated,
        bool conflict,
        bool outOfScope,
        int classSetSize
    )
    {
        if (conflict || outOfScope || classSetSize > 1)
        {
            return 1;
        }

        var allRight = calibrated.Aggregate(1.0, (p, c) => p * c);
        return Math.Round(1 - allRight, 9);
    }
}

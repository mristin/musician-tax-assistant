using System.Globalization;

namespace MusicianTax.Reconciliation;

/// <summary>
/// A Fellegi–Sunter pair model (DESIGN.md §7.8.2): every comparison yields a level; the
/// weight of a level is log(m / u), with m = P(level | match) and u = P(level | non-match)
/// counted on labelled candidate pairs (add-one smoothing). The score of a pair is the sum.
/// </summary>
public sealed record PairModel
{
    /// <summary>Comparison names, in order.</summary>
    public required IReadOnlyList<string> Comparisons { get; init; }

    /// <summary>Comparison → level → weight.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlyDictionary<string, double>
    > Weights { get; init; }

    /// <summary>Pairs scoring at least this are matches (chosen on validation).</summary>
    public required double Threshold { get; init; }

    public required int Matches { get; init; }

    public required int NonMatches { get; init; }

    public double Score(IReadOnlyList<string> levels)
    {
        double s = 0;
        for (var i = 0; i < Comparisons.Count; i++)
        {
            if (Weights[Comparisons[i]].TryGetValue(levels[i], out var w))
            {
                s += w;
            }
        }

        return s;
    }

    /// <summary>The level of a comparison when a value is missing on either side.</summary>
    public const string MissingLevel = "na";

    public static PairModel Fit(
        IReadOnlyList<string> comparisons,
        IEnumerable<(IReadOnlyList<string> Levels, bool Match)> pairs,
        double threshold
    )
    {
        var m = comparisons
            .Select(_ => new SortedDictionary<string, int>(StringComparer.Ordinal))
            .ToList();
        var u = comparisons
            .Select(_ => new SortedDictionary<string, int>(StringComparer.Ordinal))
            .ToList();
        int matches = 0,
            nonMatches = 0;
        foreach (var (levels, match) in pairs)
        {
            var target = match ? m : u;
            if (match)
            {
                matches++;
            }
            else
            {
                nonMatches++;
            }

            for (var i = 0; i < comparisons.Count; i++)
            {
                target[i][levels[i]] = target[i].GetValueOrDefault(levels[i]) + 1;
            }
        }

        var weights = new SortedDictionary<string, IReadOnlyDictionary<string, double>>(
            StringComparer.Ordinal
        );
        for (var i = 0; i < comparisons.Count; i++)
        {
            var levels = m[i].Keys.Union(u[i].Keys).Order(StringComparer.Ordinal).ToList();
            var k = levels.Count;
            var w = new SortedDictionary<string, double>(StringComparer.Ordinal);
            foreach (var level in levels)
            {
                var pm = (m[i].GetValueOrDefault(level) + 1.0) / (matches + k);
                var pu = (u[i].GetValueOrDefault(level) + 1.0) / (nonMatches + k);
                // A value that could not be read is no evidence either way. Fitted on
                // annotated pairs, "na" occurs almost only in non-matches (true matches
                // always carry the printed values), which would punish every unreadable
                // field of a real document.
                w[level] = level == MissingLevel ? 0 : Math.Round(Math.Log(pm / pu), 6);
            }

            weights[comparisons[i]] = w;
        }

        return new PairModel
        {
            Comparisons = comparisons,
            Weights = weights,
            Threshold = threshold,
            Matches = matches,
            NonMatches = nonMatches,
        };
    }

    public override string ToString() =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"{Comparisons.Count} comparisons, threshold {Threshold}"
        );
}

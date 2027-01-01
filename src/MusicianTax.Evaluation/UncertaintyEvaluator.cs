using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MusicianTax.Classification;
using MusicianTax.Constraints;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Schema;
using MusicianTax.Uncertainty;

namespace MusicianTax.Evaluation;

/// <summary>What the uncertainty layer sees of one document, with its truth.</summary>
public sealed record UncertaintyItem
{
    public required string DocumentId { get; init; }

    public required string Split { get; init; }

    public required IReadOnlyDictionary<
        string,
        (string? Truth, IReadOnlyList<ScoredValue> Scores)
    > Heads { get; init; }

    public required bool OutOfScope { get; init; }

    /// <summary>Present header values: raw score and whether the value equals the annotation.</summary>
    public required IReadOnlyList<(string Field, double Score, bool Correct)> Values { get; init; }

    public required bool Conflict { get; init; }

    /// <summary>Header fields the extractor left ambiguous or illegible.</summary>
    public required int Unresolved { get; init; }

    /// <summary>Any header field (but currency) wrong, missed or spurious.</summary>
    public required bool HasError { get; init; }
}

public sealed record CoverageRow(
    string Head,
    double Alpha,
    int Documents,
    double Coverage,
    double MeanSetSize,
    double Singletons
);

public sealed record CalibrationRow(string Scores, int Values, double Ece, double Brier);

public sealed record BudgetRow(double ReviewedShare, double ErrorsCaught);

/// <summary>The result of <c>mtax calibrate eval</c> (DESIGN.md §7.9.4).</summary>
public sealed record UncertaintyEvaluation
{
    public required string Dataset { get; init; }

    public required string Label { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Documents { get; init; }

    public required IReadOnlyList<CoverageRow> Coverage { get; init; }

    public required IReadOnlyList<CalibrationRow> Calibration { get; init; }

    public required double AcceptThreshold { get; init; }

    public required double AcceptedShare { get; init; }

    public required double? AcceptedPrecision { get; init; }

    public required int DocumentsWithError { get; init; }

    public required double? RiskAuroc { get; init; }

    public required IReadOnlyList<BudgetRow> Budget { get; init; }

    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, $"uncertainty-{Label}");
        File.WriteAllBytes(stem + ".json", Json.ToBytes(this));
        File.WriteAllText(stem + ".md", ToMarkdown());
    }

    public string ToMarkdown()
    {
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("0.00", CultureInfo.InvariantCulture) : "–";
        static string F(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"# Uncertainty evaluation: {Label} on {Dataset}"
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Splits {string.Join(", ", Splits)}; {Documents} in-scope documents."
        );
        sb.AppendLine();
        sb.AppendLine("## Conformal prediction sets");
        sb.AppendLine();
        sb.AppendLine(
            "| Head | Target coverage | Documents | Coverage | Mean set size | Singletons |"
        );
        sb.AppendLine("|---|---:|---:|---:|---:|---:|");
        foreach (var c in Coverage)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {c.Head} | {P(1 - c.Alpha)} | {c.Documents} | {P(c.Coverage)} | {F(c.MeanSetSize)} | {P(c.Singletons)} |"
            );
        }

        sb.AppendLine();
        sb.AppendLine("## Field confidence (present header values)");
        sb.AppendLine();
        sb.AppendLine("| Scores | Values | ECE (10 bins) | Brier |");
        sb.AppendLine("|---|---:|---:|---:|");
        foreach (var c in Calibration)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {c.Scores} | {c.Values} | {F(c.Ece)} | {F(c.Brier)} |"
            );
        }

        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Auto-accept at calibrated confidence ≥ {F(AcceptThreshold)}: {P(AcceptedShare)} % of present values, precision {P(AcceptedPrecision)} %."
        );
        sb.AppendLine();
        sb.AppendLine("## Review priority");
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"{DocumentsWithError} of {Documents} documents have at least one header error. AUROC of the risk score: {P(RiskAuroc)}."
        );
        sb.AppendLine();
        sb.AppendLine(
            "| Documents reviewed (highest risk first) | Share of documents with errors caught |"
        );
        sb.AppendLine("|---:|---:|");
        foreach (var b in Budget)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {P(b.ReviewedShare)} | {P(b.ErrorsCaught)} |"
            );
        }

        return sb.ToString();
    }
}

public sealed record UncertaintyRequest
{
    public required string DatasetDir { get; init; }

    public required string IngestedDir { get; init; }

    public required string ClassifierDir { get; init; }

    public required string ExtractorDir { get; init; }

    public IReadOnlyList<string> Splits { get; init; } = [];

    public int? Threads { get; init; }
}

/// <summary>Fits and scores calibration, conformal sets and review priority (DESIGN.md §7.9).</summary>
public static class UncertaintyEvaluator
{
    public static readonly IReadOnlyList<double> Alphas = [0.1, 0.05];

    public const double TargetPrecision = 0.99;

    public static (
        List<UncertaintyItem> Items,
        string ClassifierVersion,
        string ExtractorVersion
    ) Collect(UncertaintyRequest request, Action<string>? progress = null)
    {
        var data = DatasetLabels.Load(request.DatasetDir, request.Splits);
        using var classifierModel = ClassifierModel.Load(request.ClassifierDir, useFusion: true);
        var classifier = new DocumentClassifier(classifierModel);
        using var extractorModel = ExtractorModel.Load(request.ExtractorDir);
        var extractor = new DocumentExtractor(extractorModel);
        var items = new ConcurrentBag<UncertaintyItem>();
        var docs = data
            .Documents.Where(d => data.Labels[d.Id].Class != DocumentClassifier.Unknown)
            .ToList();
        var done = 0;
        Parallel.ForEach(
            docs,
            new ParallelOptions
            {
                MaxDegreeOfParallelism = request.Threads ?? Environment.ProcessorCount,
            },
            d =>
            {
                var labels = data.Labels[d.Id];
                var doc = Json.Read<IngestedDocument>(
                    Path.Combine(request.IngestedDir, d.Id + ".json")
                );
                var profile = data.ProfilesByWorld.GetValueOrDefault(d.WorldId);
                var c = classifier.Classify(doc, profile);
                var extraction = extractor.Extract(
                    doc,
                    ExtractionExport.ClosedClass(c),
                    profile,
                    subtype: c.Subtype.Value
                );
                var report = ConstraintChecker.Check(extraction);
                var truth = Json.Read<DocumentAnnotation>(
                    Path.Combine(request.DatasetDir, "annotations", d.Id + ".json")
                );
                var outcome = ExtractionEvaluator.Score(d.Id, truth.Fields, report.Fields);
                var heads = new SortedDictionary<string, (string?, IReadOnlyList<ScoredValue>)>(
                    StringComparer.Ordinal
                )
                {
                    ["class"] = (labels.Class, c.ClassHead.Scores),
                    ["subtype"] = (labels.Subtype, c.Subtype.Scores),
                };
                if (c.Purpose is { } p && labels.Purpose is not null)
                {
                    heads["purpose"] = (labels.Purpose, p.Scores);
                }

                items.Add(
                    new UncertaintyItem
                    {
                        DocumentId = d.Id,
                        Split = d.Split,
                        Heads = heads,
                        OutOfScope = c.OutOfScope.IsOutOfScope,
                        Values =
                        [
                            .. outcome
                                .Fields.Where(f =>
                                    f.PredictedState == FieldStates.Present
                                    && f.Field != "printed_vat_treatment"
                                )
                                .Select(f =>
                                    (
                                        f.Field,
                                        extraction.Scores.GetValueOrDefault(f.Field, 1.0),
                                        f.Correct
                                    )
                                ),
                        ],
                        Conflict = report.Checks.Any(x => x.Status == CheckStatus.Violated),
                        Unresolved = outcome.Fields.Count(f =>
                            f.PredictedState is FieldStates.Ambiguous or FieldStates.Illegible
                        ),
                        // Currency is never read from the page (§7.5), so no confidence can flag it.
                        HasError = outcome.Fields.Any(f =>
                            f.Field != "currency"
                            && DocumentOutcome.FieldCounts(f) is { Fp: > 0 } or { Fn: > 0 }
                        ),
                    }
                );
                var n = Interlocked.Increment(ref done);
                if (n % 100 == 0)
                {
                    progress?.Invoke($"{n}/{docs.Count} documents");
                }
            }
        );
        return (
            [.. items.OrderBy(i => i.DocumentId, StringComparer.Ordinal)],
            classifierModel.Spec.ModelVersion,
            extractorModel.Spec.ModelVersion
        );
    }

    public static CalibrationModel Fit(
        string dataset,
        string classifierVersion,
        string extractorVersion,
        IReadOnlyList<UncertaintyItem> items
    )
    {
        var conformal = new List<ConformalHead>();
        foreach (var head in new[] { "class", "subtype", "purpose" })
        {
            var scores = items
                .Where(i => i.Heads.TryGetValue(head, out var h) && h.Truth is not null)
                .Select(i =>
                    ConformalHead.Nonconformity(i.Heads[head].Scores, i.Heads[head].Truth!)
                )
                .ToList();
            foreach (var alpha in Alphas)
            {
                conformal.Add(ConformalHead.Fit(head, alpha, scores));
            }
        }

        var samples = items.SelectMany(i => i.Values).Select(v => (v.Score, v.Correct)).ToList();
        var iso = Isotonic.Fit(samples);
        return new CalibrationModel
        {
            ClassifierVersion = classifierVersion,
            ExtractorVersion = extractorVersion,
            Dataset = dataset,
            Conformal = conformal,
            Fields = iso,
            AcceptThreshold = AcceptThreshold(
                samples.Select(s => (iso.Apply(s.Score), s.Correct)).ToList(),
                TargetPrecision
            ),
            TargetPrecision = TargetPrecision,
            CalibrationDocuments = items.Count,
            CalibrationValues = samples.Count,
        };
    }

    /// <summary>The lowest calibrated value whose accepted set (values at or above it) reaches the precision.</summary>
    internal static double AcceptThreshold(List<(double P, bool Correct)> calibrated, double target)
    {
        var best = 1.000001;
        foreach (var t in calibrated.Select(c => c.P).Distinct().OrderDescending())
        {
            var accepted = calibrated.Where(c => c.P >= t).ToList();
            if ((double)accepted.Count(c => c.Correct) / accepted.Count >= target)
            {
                best = t;
            }
            else
            {
                break;
            }
        }

        return best;
    }

    public static UncertaintyEvaluation Evaluate(
        CalibrationModel model,
        IReadOnlyList<UncertaintyItem> items,
        string dataset,
        string label,
        IReadOnlyList<string> splits
    )
    {
        var coverage = new List<CoverageRow>();
        foreach (var c in model.Conformal)
        {
            var mine = items
                .Where(i => i.Heads.TryGetValue(c.Head, out var h) && h.Truth is not null)
                .ToList();
            var sets = mine.Select(i =>
                    (Set: c.Set(i.Heads[c.Head].Scores), Truth: i.Heads[c.Head].Truth!)
                )
                .ToList();
            coverage.Add(
                new CoverageRow(
                    c.Head,
                    c.Alpha,
                    mine.Count,
                    sets.Count == 0
                        ? 0
                        : (double)sets.Count(s => s.Set.Contains(s.Truth)) / sets.Count,
                    sets.Count == 0 ? 0 : sets.Average(s => s.Set.Count),
                    sets.Count == 0 ? 0 : (double)sets.Count(s => s.Set.Count == 1) / sets.Count
                )
            );
        }

        var values = items.SelectMany(i => i.Values).ToList();
        CalibrationRow Row(string name, Func<double, double> p)
        {
            var pairs = values.Select(v => (P: Math.Clamp(p(v.Score), 0, 1), v.Correct)).ToList();
            double ece = 0;
            for (var b = 0; b < 10; b++)
            {
                var bin = pairs.Where(x => Math.Min(9, (int)(x.P * 10)) == b).ToList();
                if (bin.Count > 0)
                {
                    ece +=
                        (double)bin.Count
                        / pairs.Count
                        * Math.Abs(bin.Average(x => x.P) - bin.Average(x => x.Correct ? 1.0 : 0.0));
                }
            }

            var brier =
                pairs.Count == 0 ? 0 : pairs.Average(x => Math.Pow(x.P - (x.Correct ? 1 : 0), 2));
            return new CalibrationRow(name, pairs.Count, Math.Round(ece, 6), Math.Round(brier, 6));
        }

        var accepted = values
            .Where(v => model.Fields.Apply(v.Score) >= model.AcceptThreshold)
            .ToList();
        var classHead = model.Head("class", 0.1);
        var risks = items
            .Select(i =>
                (
                    Risk: ReviewPriority.Risk(
                        i.Values.Select(v => model.Fields.Apply(v.Score)),
                        i.Conflict || i.Unresolved > 0,
                        i.OutOfScope,
                        classHead?.Set(i.Heads["class"].Scores).Count ?? 1
                    ),
                    i.HasError,
                    i.DocumentId
                )
            )
            .OrderByDescending(r => r.Risk)
            .ThenBy(r => r.DocumentId, StringComparer.Ordinal)
            .ToList();
        var errors = risks.Count(r => r.HasError);
        var budget = new List<BudgetRow>();
        foreach (var share in new[] { 0.05, 0.1, 0.2, 0.3, 0.5 })
        {
            var k = (int)Math.Round(share * risks.Count);
            budget.Add(
                new BudgetRow(
                    share,
                    errors == 0 ? 0 : (double)risks.Take(k).Count(r => r.HasError) / errors
                )
            );
        }

        return new UncertaintyEvaluation
        {
            Dataset = dataset,
            Label = label,
            Splits = splits,
            Documents = items.Count,
            Coverage = coverage,
            Calibration = [Row("raw", s => s), Row("calibrated", model.Fields.Apply)],
            AcceptThreshold = model.AcceptThreshold,
            AcceptedShare = values.Count == 0 ? 0 : (double)accepted.Count / values.Count,
            AcceptedPrecision =
                accepted.Count == 0
                    ? null
                    : (double)accepted.Count(v => v.Correct) / accepted.Count,
            DocumentsWithError = errors,
            RiskAuroc = ClassificationMetrics.Auroc([.. risks.Select(r => (r.Risk, r.HasError))]),
            Budget = budget,
        };
    }
}

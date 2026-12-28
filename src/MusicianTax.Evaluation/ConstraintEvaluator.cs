using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MusicianTax.Classification;
using MusicianTax.Constraints;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>The checks of one document.</summary>
public sealed record ConstraintRow
{
    public required string DocumentId { get; init; }

    public required string World { get; init; }

    public required string Split { get; init; }

    public required bool Inconsistent { get; init; }

    /// <summary>Check name → status on the annotation's fields.</summary>
    public required IReadOnlyDictionary<string, CheckStatus> Truth { get; init; }

    /// <summary>Check name → status on the extracted fields after the decisions.</summary>
    public required IReadOnlyDictionary<string, CheckStatus> Predicted { get; init; }

    public required Counts Before { get; init; }

    public required Counts After { get; init; }

    public required int Decisions { get; init; }

    public required int DecisionsCorrect { get; init; }

    public bool Conflict => Predicted.Values.Any(s => s == CheckStatus.Violated);
}

/// <summary>The result of <c>mtax check eval</c> (DESIGN.md §7.6.4).</summary>
public sealed record ConstraintEvaluation
{
    public required string Dataset { get; init; }

    public required string Label { get; init; }

    public required string ExtractorVersion { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Documents { get; init; }

    public required int InconsistentDocuments { get; init; }

    public required ValueMetrics Before { get; init; }

    public required ValueMetrics After { get; init; }

    public required int Decisions { get; init; }

    public required int DecisionsCorrect { get; init; }

    /// <summary>Documents with a violated check against the deliberately inconsistent ones.</summary>
    public required ValueMetrics Conflicts { get; init; }

    /// <summary>Consistent documents with a conflict whose annotation passes every check (extraction errors).</summary>
    public required int FalseConflictsFromExtraction { get; init; }

    /// <summary>Consistent documents whose annotation violates a check (wrong checks; must be zero).</summary>
    public required int FalseConflictsOnTruth { get; init; }

    /// <summary>Check → status → count, on the annotations of consistent documents.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlyDictionary<string, int>
    > TruthChecks { get; init; }

    /// <summary>Check → status → count, on the extracted fields of all documents.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlyDictionary<string, int>
    > PredictedChecks { get; init; }

    public IReadOnlyList<ConstraintRow> Rows { get; init; } = [];

    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, $"constraints-{Label}");
        File.WriteAllBytes(stem + ".json", Json.ToBytes(this with { Rows = [] }));
        File.WriteAllText(stem + ".md", ToMarkdown());
        File.WriteAllBytes(stem + "-documents.jsonl", Json.ToJsonLines(Rows));
    }

    public string ToMarkdown()
    {
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("0.00", CultureInfo.InvariantCulture) : "–";
        var sb = new StringBuilder();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"# Constraint evaluation: {Label} on {Dataset}"
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Extractor `{ExtractorVersion}`, splits {string.Join(", ", Splits)}; {Documents} documents, {InconsistentDocuments} deliberately inconsistent."
        );
        sb.AppendLine();
        sb.AppendLine("| Field values | TP | FP | FN | Precision | Recall | F1 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (var (n, m) in new[] { ("before the checks", Before), ("after the checks", After) })
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {n} | {m.Tp} | {m.Fp} | {m.Fn} | {P(m.Precision)} | {P(m.Recall)} | {P(m.F1)} |"
            );
        }

        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Decisions: {Decisions} readings replaced, {DecisionsCorrect} of them now equal the annotation."
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Conflicts against deliberately inconsistent documents: precision {P(Conflicts.Precision)}, recall {P(Conflicts.Recall)} (TP {Conflicts.Tp}, FP {Conflicts.Fp}, FN {Conflicts.Fn}). False conflicts on consistent documents: {FalseConflictsFromExtraction} from extraction errors, {FalseConflictsOnTruth} where the annotation itself fails a check."
        );
        void Table(string title, IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> t)
        {
            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"## {title}");
            sb.AppendLine();
            sb.AppendLine("| Check | satisfied | violated | not checkable |");
            sb.AppendLine("|---|---:|---:|---:|");
            foreach (var (name, counts) in t)
            {
                int C(CheckStatus s) => counts.GetValueOrDefault(s.ToString());
                sb.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"| {name} | {C(CheckStatus.Satisfied)} | {C(CheckStatus.Violated)} | {C(CheckStatus.NotCheckable)} |"
                );
            }
        }

        Table("Checks on the annotations (consistent documents)", TruthChecks);
        Table("Checks on the extracted fields", PredictedChecks);
        return sb.ToString();
    }
}

/// <summary>What to evaluate.</summary>
public sealed record ConstraintRequest
{
    public required string DatasetDir { get; init; }

    public required string IngestedDir { get; init; }

    public required string ClassifierDir { get; init; }

    public required string ExtractorDir { get; init; }

    public IReadOnlyList<string> Splits { get; init; } = [];

    public required string Label { get; init; }

    public int? Threads { get; init; }
}

/// <summary>Scores the checks (DESIGN.md §7.6.4).</summary>
public static class ConstraintEvaluator
{
    public static ConstraintEvaluation Run(
        ConstraintRequest request,
        Action<string>? progress = null
    )
    {
        var data = DatasetLabels.Load(request.DatasetDir, request.Splits);
        using var classifierModel = ClassifierModel.Load(request.ClassifierDir, useFusion: true);
        var classifier = new DocumentClassifier(classifierModel);
        using var model = ExtractorModel.Load(request.ExtractorDir);
        var extractor = new DocumentExtractor(model);
        var rows = new ConcurrentBag<ConstraintRow>();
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
                var doc = Json.Read<IngestedDocument>(
                    Path.Combine(request.IngestedDir, d.Id + ".json")
                );
                var profile = data.ProfilesByWorld.GetValueOrDefault(d.WorldId);
                var classified = classifier.Classify(doc, profile);
                var cls = ExtractionExport.ClosedClass(classified);
                var extraction = extractor.Extract(
                    doc,
                    cls,
                    profile,
                    subtype: classified.Subtype.Value
                );
                var report = ConstraintChecker.Check(extraction);
                var annotation = Json.Read<DocumentAnnotation>(
                    Path.Combine(request.DatasetDir, "annotations", d.Id + ".json")
                );
                var before = ExtractionEvaluator.Score(d.Id, annotation.Fields, extraction.Fields);
                var after = ExtractionEvaluator.Score(d.Id, annotation.Fields, report.Fields);
                var correctAfter = after
                    .Fields.Where(f => f.Correct)
                    .Select(f => f.Field)
                    .ToHashSet(StringComparer.Ordinal);
                rows.Add(
                    new ConstraintRow
                    {
                        DocumentId = d.Id,
                        World = d.WorldId,
                        Split = d.Split,
                        Inconsistent = annotation.DeliberatelyInconsistent,
                        Truth = Checks
                            .Run(Checks.ValuesOf(annotation.Fields))
                            .ToDictionary(c => c.Name, c => c.Status, StringComparer.Ordinal),
                        Predicted = report.Checks.ToDictionary(
                            c => c.Name,
                            c => c.Status,
                            StringComparer.Ordinal
                        ),
                        Before = before.Total(),
                        After = after.Total(),
                        Decisions = report.Decisions.Count,
                        DecisionsCorrect = report.Decisions.Count(x =>
                            correctAfter.Contains(x.Field)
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
        var ordered = rows.OrderBy(r => r.DocumentId, StringComparer.Ordinal).ToList();
        static Counts Sum(IEnumerable<Counts> c) => c.Aggregate(Counts.Zero, (a, b) => a + b);
        static SortedDictionary<string, IReadOnlyDictionary<string, int>> Tally(
            IEnumerable<IReadOnlyDictionary<string, CheckStatus>> all
        )
        {
            var t = new SortedDictionary<string, SortedDictionary<string, int>>(
                StringComparer.Ordinal
            );
            foreach (var checks in all)
            {
                foreach (var (name, status) in checks)
                {
                    if (!t.TryGetValue(name, out var c))
                    {
                        c = new SortedDictionary<string, int>(StringComparer.Ordinal);
                        t[name] = c;
                    }

                    c[status.ToString()] = c.GetValueOrDefault(status.ToString()) + 1;
                }
            }

            return new SortedDictionary<string, IReadOnlyDictionary<string, int>>(
                t.ToDictionary(kv => kv.Key, kv => (IReadOnlyDictionary<string, int>)kv.Value),
                StringComparer.Ordinal
            );
        }

        var consistent = ordered.Where(r => !r.Inconsistent).ToList();
        return new ConstraintEvaluation
        {
            Dataset = Json.Read<DatasetManifest>(
                Path.Combine(request.DatasetDir, "dataset.json")
            ).Name,
            Label = request.Label,
            ExtractorVersion = model.Spec.ModelVersion,
            Splits =
                request.Splits.Count > 0
                    ? request.Splits
                    : [.. ordered.Select(r => r.Split).Distinct().Order(StringComparer.Ordinal)],
            Documents = ordered.Count,
            InconsistentDocuments = ordered.Count(r => r.Inconsistent),
            Before = ValueMetrics.Of(Sum(ordered.Select(r => r.Before))),
            After = ValueMetrics.Of(Sum(ordered.Select(r => r.After))),
            Decisions = ordered.Sum(r => r.Decisions),
            DecisionsCorrect = ordered.Sum(r => r.DecisionsCorrect),
            Conflicts = ValueMetrics.Of(
                new Counts(
                    ordered.Count(r => r.Conflict && r.Inconsistent),
                    ordered.Count(r => r.Conflict && !r.Inconsistent),
                    ordered.Count(r => !r.Conflict && r.Inconsistent)
                )
            ),
            FalseConflictsFromExtraction = consistent.Count(r =>
                r.Conflict && r.Truth.Values.All(s => s != CheckStatus.Violated)
            ),
            FalseConflictsOnTruth = consistent.Count(r =>
                r.Truth.Values.Any(s => s == CheckStatus.Violated)
            ),
            TruthChecks = Tally(consistent.Select(r => r.Truth)),
            PredictedChecks = Tally(ordered.Select(r => r.Predicted)),
            Rows = ordered,
        };
    }
}

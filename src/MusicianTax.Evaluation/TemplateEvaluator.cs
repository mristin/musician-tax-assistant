using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MusicianTax.Classification;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Schema;
using MusicianTax.Templates;

namespace MusicianTax.Evaluation;

/// <summary>Clustering quality at one threshold (B-cubed against issuer and layout family).</summary>
public sealed record ClusterScore(
    double Threshold,
    int Clusters,
    double Precision,
    double Recall,
    double F1
);

/// <summary>Header fields of documents after the first of their cluster, with and without its template.</summary>
public sealed record TransferScore
{
    public required string Policy { get; init; }

    public required int Documents { get; init; }

    public required ValueMetrics Model { get; init; }

    public required ValueMetrics WithTemplate { get; init; }

    /// <summary>Errors (false positives plus false negatives, per field) the template removed.</summary>
    public required int Fixed { get; init; }

    /// <summary>Errors the template added.</summary>
    public required int Broken { get; init; }

    /// <summary>Per field: model F1, template F1.</summary>
    public required IReadOnlyDictionary<
        string,
        (double? Model, double? Template)
    > Fields { get; init; }
}

/// <summary>The result of <c>mtax template eval</c> (DESIGN.md §7.7.4).</summary>
public sealed record TemplateEvaluation
{
    public required string Dataset { get; init; }

    public required string Label { get; init; }

    public required string ExtractorVersion { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Documents { get; init; }

    public required int Issuers { get; init; }

    public required IReadOnlyList<ClusterScore> Clustering { get; init; }

    public required double Threshold { get; init; }

    public required int Templates { get; init; }

    public required IReadOnlyList<TransferScore> Transfer { get; init; }

    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, $"templates-{Label}");
        File.WriteAllBytes(stem + ".json", Json.ToBytes(this));
        File.WriteAllText(stem + ".md", ToMarkdown());
    }

    public string ToMarkdown()
    {
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("0.00", CultureInfo.InvariantCulture) : "–";
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# Template evaluation: {Label} on {Dataset}");
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Extractor `{ExtractorVersion}`, splits {string.Join(", ", Splits)}; {Documents} documents with words from {Issuers} issuer layouts (issuer × family). Clusters are formed within each split."
        );
        sb.AppendLine();
        sb.AppendLine("## Clustering (B-cubed against issuer and layout family)");
        sb.AppendLine();
        sb.AppendLine("| Threshold | Clusters | Precision | Recall | F1 |");
        sb.AppendLine("|---:|---:|---:|---:|---:|");
        foreach (var c in Clustering)
        {
            var mark = Math.Abs(c.Threshold - Threshold) < 1e-9 ? " **(used)**" : "";
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {c.Threshold.ToString("0.00", CultureInfo.InvariantCulture)}{mark} | {c.Clusters} | {P(c.Precision)} | {P(c.Recall)} | {P(c.F1)} |"
            );
        }

        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"## Templates learned from the first document of each cluster ({Templates} templates)"
        );
        sb.AppendLine();
        sb.AppendLine(
            "| Policy | Documents | Model F1 | With template F1 | Precision | Recall | Fixed | Broken |"
        );
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var t in Transfer)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {t.Policy} | {t.Documents} | {P(t.Model.F1)} | {P(t.WithTemplate.F1)} | {P(t.WithTemplate.Precision)} | {P(t.WithTemplate.Recall)} | {t.Fixed} | {t.Broken} |"
            );
        }

        if (Transfer.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine(
                "| Field | Model F1 | "
                    + string.Join(" | ", Transfer.Select(t => t.Policy + " F1"))
                    + " |"
            );
            sb.AppendLine("|---|---:|" + string.Concat(Transfer.Select(_ => "---:|")));
            foreach (var f in Transfer[0].Fields.Keys)
            {
                sb.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"| {f} | {P(Transfer[0].Fields[f].Model)} | {string.Join(" | ", Transfer.Select(t => P(t.Fields[f].Template)))} |"
                );
            }
        }

        return sb.ToString();
    }
}

public sealed record TemplateRequest
{
    public required string DatasetDir { get; init; }

    public required string IngestedDir { get; init; }

    public required string ClassifierDir { get; init; }

    public required string ExtractorDir { get; init; }

    public IReadOnlyList<string> Splits { get; init; } = [];

    public required string Label { get; init; }

    /// <summary>Fixed threshold (test runs); null: the best of the sweep on these splits.</summary>
    public double? Threshold { get; init; }

    public int? Threads { get; init; }
}

/// <summary>Scores template discovery and transfer (DESIGN.md §7.7.4).</summary>
public static class TemplateEvaluator
{
    public static readonly IReadOnlyList<double> Thresholds =
    [
        0.30,
        0.35,
        0.40,
        0.45,
        0.50,
        0.55,
        0.60,
        0.65,
        0.70,
        0.75,
        0.80,
        0.85,
        0.90,
    ];

    private sealed record Item(
        DocumentRecord Doc,
        IngestedDocument Ingested,
        Fingerprint Fingerprint
    );

    public static TemplateEvaluation Run(TemplateRequest request, Action<string>? progress = null)
    {
        var data = DatasetLabels.Load(request.DatasetDir, request.Splits);
        var parallel = new ParallelOptions
        {
            MaxDegreeOfParallelism = request.Threads ?? Environment.ProcessorCount,
        };
        var bag = new ConcurrentBag<Item>();
        Parallel.ForEach(
            data.Documents.Where(d => data.Labels[d.Id].Class != DocumentClassifier.Unknown),
            parallel,
            d =>
            {
                var doc = Json.Read<IngestedDocument>(
                    Path.Combine(request.IngestedDir, d.Id + ".json")
                );
                if (doc.Words.Count > 0)
                {
                    bag.Add(new Item(d, doc, Fingerprints.Of(doc)));
                }
            }
        );
        var items = bag.OrderBy(i => i.Doc.Id, StringComparer.Ordinal).ToList();
        var bySplit = items
            .GroupBy(i => i.Doc.Split)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();
        progress?.Invoke($"{items.Count} fingerprints");

        var index = items
            .Select((it, k) => (it.Doc.Id, k))
            .ToDictionary(x => x.Id, x => x.k, StringComparer.Ordinal);
        int[] ClusterAll(double threshold)
        {
            var result = new int[items.Count];
            foreach (var g in bySplit)
            {
                var members = g.ToList();
                var c = Fingerprints.Cluster([.. members.Select(m => m.Fingerprint)], threshold);
                for (var k = 0; k < members.Count; k++)
                {
                    result[index[members[k].Doc.Id]] = index[members[c[k]].Doc.Id];
                }
            }

            return result;
        }

        var sweep = new List<ClusterScore>();
        foreach (var t in Thresholds)
        {
            sweep.Add(
                BCubed(
                    t,
                    ClusterAll(t),
                    [.. items.Select(i => i.Doc.Split + "/" + i.Doc.IssuerId + "/" + i.Doc.Family)]
                )
            );
        }

        var threshold = request.Threshold ?? sweep.MaxBy(s => s.F1)!.Threshold;
        var clusters = ClusterAll(threshold);
        if (
            request.Threshold is { } fixedT
            && sweep.All(s => Math.Abs(s.Threshold - fixedT) > 1e-9)
        )
        {
            sweep.Add(
                BCubed(
                    fixedT,
                    clusters,
                    [.. items.Select(i => i.Doc.Split + "/" + i.Doc.IssuerId + "/" + i.Doc.Family)]
                )
            );
        }

        using var classifierModel = ClassifierModel.Load(request.ClassifierDir, useFusion: true);
        var classifier = new DocumentClassifier(classifierModel);
        using var model = ExtractorModel.Load(request.ExtractorDir);
        var extractor = new DocumentExtractor(model);
        var groups = Enumerable
            .Range(0, items.Count)
            .GroupBy(i => clusters[i])
            .Where(g => g.Count() >= 2)
            .Select(g => g.OrderBy(i => items[i].Doc.Id, StringComparer.Ordinal).ToList())
            .ToList();
        var policies = new[]
        {
            TemplatePolicy.Resolve,
            TemplatePolicy.Override,
            TemplatePolicy.Adaptive,
        };
        var outcomes =
            new ConcurrentBag<(
                TemplatePolicy Policy,
                DocumentOutcome Model,
                DocumentOutcome Template
            )>();
        var done = 0;
        Parallel.ForEach(groups, parallel, members =>
        {
            string Truth(Item it) => it.Doc.Id;
            var first = items[members[0]];
            var profile0 = data.ProfilesByWorld.GetValueOrDefault(first.Doc.WorldId);
            var classified0 = classifier.Classify(first.Ingested, profile0);
            var cls0 = ExtractionExport.ClosedClass(classified0);
            var subtype0 = classified0.Subtype.Value;
            var reviewed = Json.Read<DocumentAnnotation>(
                Path.Combine(request.DatasetDir, "annotations", Truth(first) + ".json")
            );
            // The fields the user had to correct on the reviewed document.
            var corrected = ExtractionEvaluator
                .Score(
                    first.Doc.Id,
                    reviewed.Fields,
                    extractor.Extract(first.Ingested, cls0, profile0, subtype: subtype0).Fields
                )
                .Fields.Where(f => DocumentOutcome.FieldCounts(f) is { } c && c.Fp + c.Fn > 0)
                .Select(f => f.Field);
            var template = TemplateLearner.Learn(
                GraphBuilder.Build(first.Ingested, profile0, cls0, subtype0),
                reviewed.Fields,
                first.Ingested.SourceSha256,
                first.Fingerprint,
                modelErrors: corrected
            );
            foreach (var m in members.Skip(1))
            {
                var it = items[m];
                var profile = data.ProfilesByWorld.GetValueOrDefault(it.Doc.WorldId);
                var classified = classifier.Classify(it.Ingested, profile);
                var cls = ExtractionExport.ClosedClass(classified);
                var truth = Json.Read<DocumentAnnotation>(
                    Path.Combine(request.DatasetDir, "annotations", Truth(it) + ".json")
                );
                var plain = ExtractionEvaluator.Score(
                    it.Doc.Id,
                    truth.Fields,
                    extractor
                        .Extract(it.Ingested, cls, profile, subtype: classified.Subtype.Value)
                        .Fields
                );
                foreach (var policy in policies)
                {
                    var with = TemplateLearner.Extract(
                        extractor,
                        it.Ingested,
                        cls,
                        profile,
                        template,
                        policy,
                        classified.Subtype.Value
                    );
                    outcomes.Add(
                        (
                            policy,
                            plain,
                            ExtractionEvaluator.Score(it.Doc.Id, truth.Fields, with.Fields)
                        )
                    );
                }
            }

            var n = Interlocked.Increment(ref done);
            if (n % 20 == 0)
            {
                progress?.Invoke($"{n}/{groups.Count} clusters");
            }
        });

        var transfer = new List<TransferScore>();
        foreach (var policy in policies)
        {
            var mine = outcomes
                .Where(o => o.Policy == policy)
                .OrderBy(o => o.Model.DocumentId, StringComparer.Ordinal)
                .ToList();
            static Counts Headers(DocumentOutcome o) =>
                o.Fields.Aggregate(Counts.Zero, (c, f) => c + DocumentOutcome.FieldCounts(f));
            var fields = new SortedDictionary<string, (double?, double?)>(StringComparer.Ordinal);
            foreach (
                var name in mine.SelectMany(o => o.Model.Fields.Select(f => f.Field))
                    .Distinct()
                    .Order(StringComparer.Ordinal)
            )
            {
                Counts Of(
                    Func<
                        (TemplatePolicy, DocumentOutcome Model, DocumentOutcome Template),
                        DocumentOutcome
                    > pick
                ) =>
                    mine.SelectMany(o => pick(o).Fields.Where(f => f.Field == name))
                        .Aggregate(Counts.Zero, (c, f) => c + DocumentOutcome.FieldCounts(f));
                fields[name] = (Of(o => o.Model).F1, Of(o => o.Template).F1);
            }

            var fixedCount = 0;
            var broken = 0;
            foreach (var o in mine)
            {
                static int Errors(FieldRow f) =>
                    DocumentOutcome.FieldCounts(f) is var c ? c.Fp + c.Fn : 0;
                var before = o.Model.Fields.ToDictionary(
                    f => f.Field,
                    Errors,
                    StringComparer.Ordinal
                );
                foreach (var f in o.Template.Fields)
                {
                    var delta = Errors(f) - before.GetValueOrDefault(f.Field);
                    fixedCount += Math.Max(0, -delta);
                    broken += Math.Max(0, delta);
                }
            }

            transfer.Add(
                new TransferScore
                {
                    Policy = policy.ToString().ToLowerInvariant(),
                    Documents = mine.Count,
                    Model = ValueMetrics.Of(
                        mine.Aggregate(Counts.Zero, (c, o) => c + Headers(o.Model))
                    ),
                    WithTemplate = ValueMetrics.Of(
                        mine.Aggregate(Counts.Zero, (c, o) => c + Headers(o.Template))
                    ),
                    Fixed = fixedCount,
                    Broken = broken,
                    Fields = fields,
                }
            );
        }

        return new TemplateEvaluation
        {
            Dataset = Json.Read<DatasetManifest>(
                Path.Combine(request.DatasetDir, "dataset.json")
            ).Name,
            Label = request.Label,
            ExtractorVersion = model.Spec.ModelVersion,
            Splits = request.Splits.Count > 0 ? request.Splits : [.. bySplit.Select(g => g.Key)],
            Documents = items.Count,
            Issuers = items
                .Select(i => i.Doc.Split + "/" + i.Doc.IssuerId + "/" + i.Doc.Family)
                .Distinct(StringComparer.Ordinal)
                .Count(),
            Clustering = [.. sweep.OrderBy(s => s.Threshold)],
            Threshold = threshold,
            Templates = groups.Count,
            Transfer = transfer,
        };
    }

    internal static ClusterScore BCubed(double threshold, int[] clusters, string[] labels)
    {
        var n = clusters.Length;
        var clusterSize = clusters.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
        var labelSize = labels
            .GroupBy(l => l, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        var both = Enumerable
            .Range(0, n)
            .GroupBy(i => (clusters[i], labels[i]))
            .ToDictionary(g => g.Key, g => g.Count());
        double p = 0;
        double r = 0;
        for (var i = 0; i < n; i++)
        {
            var common = both[(clusters[i], labels[i])];
            p += (double)common / clusterSize[clusters[i]];
            r += (double)common / labelSize[labels[i]];
        }

        p = n == 0 ? 0 : p / n;
        r = n == 0 ? 0 : r / n;
        return new ClusterScore(
            threshold,
            clusterSize.Count,
            p,
            r,
            p + r == 0 ? 0 : 2 * p * r / (p + r)
        );
    }
}

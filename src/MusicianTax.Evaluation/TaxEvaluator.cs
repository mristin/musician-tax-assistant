using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MusicianTax.Classification;
using MusicianTax.Constraints;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Reconciliation;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.Evaluation;

public sealed record TaxPositionScore(
    string Key,
    long TruthGross,
    long PredictedGross,
    int ExactArchives,
    int Archives
);

/// <summary>The result of <c>mtax tax eval</c> (DESIGN.md §7.11.3).</summary>
public sealed record TaxEvaluation
{
    public required string Dataset { get; init; }

    public required string Label { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Archives { get; init; }

    public required IReadOnlyList<TaxPositionScore> Positions { get; init; }

    /// <summary>Σ |predicted − truth| / Σ truth over archives and positions (gross).</summary>
    public required double RelativeError { get; init; }

    /// <summary>Share of (archive, position) pairs with a non-zero total whose gross is exactly right.</summary>
    public required double ExactShare { get; init; }

    public required double OutputVatRelativeError { get; init; }

    public required double InputVatRelativeError { get; init; }

    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, $"tax-{Label}");
        File.WriteAllBytes(stem + ".json", Json.ToBytes(this));
        File.WriteAllText(stem + ".md", ToMarkdown());
    }

    public string ToMarkdown()
    {
        static string P(double v) => (100 * v).ToString("0.00", CultureInfo.InvariantCulture);
        static string E(long m) => (m / 100m).ToString("#,##0.00", CultureInfo.InvariantCulture);
        var sb = new StringBuilder();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"# Tax draft evaluation: {Label} on {Dataset}"
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Splits {string.Join(", ", Splits)}: {Archives} archives. Drafts from the pipeline (classifier, extractor, checks, reconciliation) against drafts from the annotations, all documents counted as reviewed."
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Gross: relative error {P(RelativeError)} %, exact totals {P(ExactShare)} % of (archive, position). VAT: output {P(OutputVatRelativeError)} %, input {P(InputVatRelativeError)} % relative error."
        );
        sb.AppendLine();
        sb.AppendLine("| Position | Truth gross (EUR) | Pipeline gross (EUR) | Exact archives |");
        sb.AppendLine("|---|---:|---:|---:|");
        foreach (var p in Positions)
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {p.Key} | {E(p.TruthGross)} | {E(p.PredictedGross)} | {p.ExactArchives} / {p.Archives} |"
            );
        }

        return sb.ToString();
    }
}

public sealed record TaxRequest
{
    public required string DatasetDir { get; init; }

    public required string IngestedDir { get; init; }

    public required string ClassifierDir { get; init; }

    public required string ExtractorDir { get; init; }

    public required string ReconcilerFile { get; init; }

    public required string MappingFile { get; init; }

    public IReadOnlyList<string> Splits { get; init; } = [];

    public required string Label { get; init; }

    public int? Threads { get; init; }

    /// <summary>If set, one JSON line per document with both drafts' view of it (error analysis).</summary>
    public string? DetailsFile { get; init; }
}

/// <summary>How the annotation draft and the pipeline draft treat one document.</summary>
public sealed record TaxDetail(
    string World,
    string Document,
    string TruthClass,
    string PredictedClass,
    string? TruthDirection,
    string PredictedDirection,
    string? TruthPurpose,
    string? PredictedPurpose,
    TaxContribution? Truth,
    TaxContribution? Predicted,
    string? TruthExcluded,
    string? PredictedExcluded
);

public static class TaxEvaluator
{
    /// <summary>Classes whose documents evidence a payment.</summary>
    public static readonly IReadOnlySet<string> Classes = new HashSet<string>(
        StringComparer.Ordinal
    )
    {
        "invoice",
        "receipt",
        "royalty_statement",
        "insurance",
        "administrative",
    };

    private sealed record Read(
        DocumentRecord Doc,
        string Class,
        string Subtype,
        string Direction,
        string? Purpose,
        DocumentFields Fields,
        DocumentFields TruthFields
    );

    public static TaxEvaluation Run(TaxRequest request, Action<string>? progress = null)
    {
        var data = DatasetLabels.Load(request.DatasetDir, request.Splits);
        var mapping = Json.Read<TaxMapping>(request.MappingFile);
        var reconciler = Json.Read<ReconcilerModel>(request.ReconcilerFile);
        var payments = Json.ReadJsonLines<PaymentEvent>(
            Path.Combine(request.DatasetDir, "payments.jsonl")
        );
        var ratesFile = Path.Combine(request.DatasetDir, "exchange_rates.json");
        var rates = File.Exists(ratesFile)
            ? new ExchangeRateTable(Json.Read<ExchangeRateSet>(ratesFile))
            : ExchangeRateTable.Empty;
        var transactions = Json.ReadJsonLines<EconomicTransaction>(
                Path.Combine(request.DatasetDir, "transactions.jsonl")
            )
            .ToDictionary(t => t.Id, StringComparer.Ordinal);
        var paidOn = new Dictionary<string, DateOnly>(StringComparer.Ordinal);
        var bookedEur = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var p in payments.Where(p => p.Date is not null))
        {
            if (p.BookedAmount is { } booked && p.Allocations.Count == 1)
            {
                var id = p.Allocations[0].TransactionId;
                // Signed like the account: refunds of an overpayment net out.
                bookedEur[id] = bookedEur.GetValueOrDefault(id) + booked.Minor;
            }

            foreach (var a in p.Allocations)
            {
                if (!paidOn.TryGetValue(a.TransactionId, out var d) || p.Date!.Value < d)
                {
                    paidOn[a.TransactionId] = p.Date!.Value;
                }
            }
        }

        using var classifierModel = ClassifierModel.Load(request.ClassifierDir, useFusion: true);
        var classifier = new DocumentClassifier(classifierModel);
        using var extractorModel = ExtractorModel.Load(request.ExtractorDir);
        var extractor = new DocumentExtractor(extractorModel);
        var read = new ConcurrentBag<Read>();
        var done = 0;
        Parallel.ForEach(
            data.Documents,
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
                var c = classifier.Classify(doc, profile);
                var cls = ExtractionExport.ClosedClass(c);
                var fields = ConstraintChecker
                    .Check(extractor.Extract(doc, cls, profile, subtype: c.Subtype.Value))
                    .Fields;
                var truth = Json.Read<DocumentAnnotation>(
                    Path.Combine(request.DatasetDir, "annotations", d.Id + ".json")
                ).Fields;
                read.Add(
                    new Read(
                        d,
                        c.OutOfScope.IsOutOfScope ? "unknown" : cls,
                        c.Subtype.Value,
                        c.Direction.Value,
                        c.Purpose?.Value,
                        fields,
                        truth
                    )
                );
                var n = Interlocked.Increment(ref done);
                if (n % 200 == 0)
                {
                    progress?.Invoke($"{n}/{data.Documents.Count} documents");
                }
            }
        );

        var positions = mapping.Positions.Select(p => p.Key).ToList();
        var truthTotals = positions.ToDictionary(p => p, _ => 0L, StringComparer.Ordinal);
        var predTotals = positions.ToDictionary(p => p, _ => 0L, StringComparer.Ordinal);
        var exact = positions.ToDictionary(p => p, _ => 0, StringComparer.Ordinal);
        var counted = positions.ToDictionary(p => p, _ => 0, StringComparer.Ordinal);
        long absError = 0,
            truthSum = 0;
        long outT = 0,
            outE = 0,
            inT = 0,
            inE = 0;
        var details = new List<TaxDetail>();
        var worlds = read.GroupBy(r => r.Doc.WorldId)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();
        foreach (var w in worlds)
        {
            var docs = w.OrderBy(r => r.Doc.Id, StringComparer.Ordinal).ToList();

            // Truth: labels, annotation fields, transactions and their payments.
            var truthItems = docs.Where(r => Classes.Contains(data.Labels[r.Doc.Id].Class))
                .Select(r =>
                {
                    var labels = data.Labels[r.Doc.Id];
                    var tx = OwnTransactions
                        .Of(r.Doc.TransactionIds, transactions)
                        .Order(StringComparer.Ordinal)
                        .ToList();
                    var dates = tx.Where(paidOn.ContainsKey).Select(t => paidOn[t]).ToList();
                    DateOnly? paid = dates.Count > 0 ? dates.Min() : null;
                    var booked = tx.Where(bookedEur.ContainsKey).Select(t => bookedEur[t]).ToList();
                    return Item(
                        r.Doc.Id,
                        labels.Direction ?? "neutral",
                        labels.Purpose,
                        r.TruthFields,
                        paid,
                        tx.Count > 0 ? string.Join("+", tx) : r.Doc.Id,
                        paid is not null ? PaymentStatus.Paid
                            : tx.Count > 0 ? PaymentStatus.NotFound
                            : PaymentStatus.Unknown,
                        Subtypes.Reverses(labels.Subtype),
                        booked.Count > 0 ? new Money(Math.Abs(booked.Sum()), Currency.Eur) : null
                    );
                })
                .ToList();

            // Pipeline: predictions, extracted fields, reconciliation for groups and payment dates.
            // Every draft class is grouped: a scanned copy of a royalty statement is evidence twice too.
            var evidence = docs.Where(r => Classes.Contains(r.Class))
                .Select(r => Evidence.Of(r.Doc.Id, r.Fields))
                .ToList();
            var lines = docs.Where(r => r.Class == "bank_statement")
                .SelectMany(r => StatementEntry.Of(r.Doc.Id, r.Fields))
                .ToList();
            var rec = Reconciler.Run(reconciler, evidence, lines);
            var group = new Dictionary<string, string>(StringComparer.Ordinal);
            var payDate = new Dictionary<string, DateOnly?>(StringComparer.Ordinal);
            var lineById = lines.ToDictionary(l => l.Id, StringComparer.Ordinal);
            var paidEur = new Dictionary<string, Money>(StringComparer.Ordinal);
            for (var g = 0; g < rec.EvidenceGroups.Count; g++)
            {
                // A partial payment counts from its first transfer.
                var dates = rec.LineGroupsOf(g)
                    .SelectMany(l => rec.LineGroups[l])
                    .Select(id => lineById[id].Date)
                    .Where(x => x is not null)
                    .ToList();
                DateOnly? date = dates.Count > 0 ? dates.Min() : null;
                // What was booked in EUR, for foreign-currency evidence (one transaction only).
                var amounts = rec.LineGroupsOf(g)
                    .Select(l =>
                        rec.LineGroups[l]
                            .Select(id => lineById[id].Amount)
                            .FirstOrDefault(a => a is not null)
                    )
                    .Where(a => a is { } m && m.Currency == Currency.Eur)
                    .Select(a => Math.Abs(a!.Value.Minor))
                    .ToList();
                var single = rec
                    .Matches.Where(m => m.EvidenceGroup == g)
                    .All(m => rec.Matches.Count(x => x.LineGroup == m.LineGroup) == 1);
                foreach (var id in rec.EvidenceGroups[g])
                {
                    group[id] = "g" + g.ToString(CultureInfo.InvariantCulture);
                    payDate[id] = date;
                    if (amounts.Count > 0 && single)
                    {
                        paidEur[id] = new Money(amounts.Sum(), Currency.Eur);
                    }
                }
            }

            var coverage = StatementCoverage.Of(
                docs.Where(r => r.Class == "bank_statement").Select(r => r.Fields)
            );
            var predItems = docs.Where(r => Classes.Contains(r.Class))
                .Select(r =>
                {
                    var paid = payDate.GetValueOrDefault(r.Doc.Id);
                    return Item(
                        r.Doc.Id,
                        r.Direction,
                        r.Purpose,
                        r.Fields,
                        paid,
                        group.GetValueOrDefault(r.Doc.Id) ?? r.Doc.Id,
                        StatementCoverage.Status(
                            r.Class,
                            r.Fields,
                            paid,
                            coverage,
                            mapping.TaxYear
                        ),
                        Subtypes.Reverses(r.Subtype),
                        paidEur.TryGetValue(r.Doc.Id, out var eur) ? eur : null
                    );
                })
                .ToList();
            var t = TaxDraftBuilder.Build(mapping, truthItems, includeUnreviewed: true, rates);
            var p = TaxDraftBuilder.Build(mapping, predItems, includeUnreviewed: true, rates);
            foreach (var key in positions)
            {
                var tg = t.Lines.Single(l => l.Key == key).Gross;
                var pg = p.Lines.Single(l => l.Key == key).Gross;
                truthTotals[key] += tg;
                predTotals[key] += pg;
                absError += Math.Abs(pg - tg);
                truthSum += tg;
                if (tg != 0 || pg != 0)
                {
                    counted[key]++;
                    exact[key] += tg == pg ? 1 : 0;
                }
            }

            if (request.DetailsFile is not null)
            {
                foreach (var r in docs)
                {
                    var id = r.Doc.Id;
                    var labels = data.Labels[id];
                    details.Add(
                        new TaxDetail(
                            w.Key,
                            id,
                            labels.Class,
                            r.Class,
                            labels.Direction,
                            r.Direction,
                            labels.Purpose,
                            r.Purpose,
                            t.Contributions.FirstOrDefault(c => c.Document == id),
                            p.Contributions.FirstOrDefault(c => c.Document == id),
                            t.Excluded.FirstOrDefault(e => e.Document == id)?.Reason,
                            p.Excluded.FirstOrDefault(e => e.Document == id)?.Reason
                        )
                    );
                }
            }

            long V(TaxDraft d, string side) => d.Vat.Where(v => v.Side == side).Sum(v => v.Vat);
            outT += V(t, "output");
            outE += Math.Abs(V(p, "output") - V(t, "output"));
            inT += V(t, "input");
            inE += Math.Abs(V(p, "input") - V(t, "input"));
        }

        if (request.DetailsFile is { } detailsFile)
        {
            File.WriteAllBytes(detailsFile, Json.ToJsonLines(details));
        }

        return new TaxEvaluation
        {
            Dataset = Json.Read<DatasetManifest>(
                Path.Combine(request.DatasetDir, "dataset.json")
            ).Name,
            Label = request.Label,
            Splits = request.Splits,
            Archives = worlds.Count,
            Positions =
            [
                .. positions.Select(k => new TaxPositionScore(
                    k,
                    truthTotals[k],
                    predTotals[k],
                    exact[k],
                    counted[k]
                )),
            ],
            RelativeError = truthSum == 0 ? 0 : (double)absError / truthSum,
            ExactShare =
                counted.Values.Sum() == 0 ? 0 : (double)exact.Values.Sum() / counted.Values.Sum(),
            OutputVatRelativeError = outT == 0 ? 0 : (double)outE / outT,
            InputVatRelativeError = inT == 0 ? 0 : (double)inE / inT,
        };
    }

    private static DraftItem Item(
        string id,
        string direction,
        string? purpose,
        DocumentFields f,
        DateOnly? paid,
        string group,
        PaymentStatus status,
        bool reverses,
        Money? paidEur
    ) =>
        new(
            id,
            direction,
            purpose,
            f.DocumentDate is FieldValue<DateOnly>.Present d ? d.Value : null,
            paid,
            f.NetTotal is FieldValue<Money>.Present n ? n.Value : null,
            f.VatTotal is FieldValue<Money>.Present v ? v.Value : null,
            f.GrossTotal is FieldValue<Money>.Present g ? g.Value : null,
            Reviewed: true,
            group,
            status,
            reverses,
            paidEur
        );
}

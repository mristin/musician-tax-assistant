using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using MusicianTax.Classification;
using MusicianTax.Extraction;
using MusicianTax.Features;
using MusicianTax.Reconciliation;
using MusicianTax.Schema;

namespace MusicianTax.Evaluation;

/// <summary>The documents of one archive with the truth that links them.</summary>
public sealed record WorldData
{
    public required string World { get; init; }

    public required IReadOnlyList<Evidence> Evidence { get; init; }

    public required IReadOnlyList<StatementEntry> Lines { get; init; }

    /// <summary>Evidence id → its transactions.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlySet<string>
    > EvidenceTransactions { get; init; }

    /// <summary>Line id → the payment it shows (null: an extracted line that matches no printed line).</summary>
    public required IReadOnlyDictionary<string, string?> LinePayment { get; init; }

    /// <summary>Payment id → the transactions it pays.</summary>
    public required IReadOnlyDictionary<
        string,
        IReadOnlySet<string>
    > PaymentTransactions { get; init; }

    public required IReadOnlyDictionary<string, Money?> TransactionGross { get; init; }

    public bool SameTransaction(string a, string b) =>
        EvidenceTransactions[a].Overlaps(EvidenceTransactions[b]);

    public bool SamePayment(string a, string b) => LinePayment[a] is { } p && p == LinePayment[b];

    /// <summary>Payment id → <c>single</c>, <c>partial</c> or <c>combined</c>.</summary>
    public IReadOnlyDictionary<string, string> PaymentKinds { get; init; } =
        new Dictionary<string, string>();

    /// <summary>The kind of the payment a line shows (<c>single</c> when unknown).</summary>
    public string PaymentKind(string line) =>
        LinePayment[line] is { } p ? PaymentKinds.GetValueOrDefault(p, "single") : "single";

    public bool Pays(string evidence, string line) =>
        LinePayment[line] is { } p
        && PaymentTransactions.TryGetValue(p, out var tx)
        && tx.Overlaps(EvidenceTransactions[evidence]);
}

/// <summary>Threshold sweep of one pair model.</summary>
public sealed record ThresholdScore(double Threshold, int Tp, int Fp, int Fn, double? F1);

/// <summary>The result of <c>mtax reconcile eval</c> (DESIGN.md §7.8.4).</summary>
public sealed record ReconciliationEvaluation
{
    public required string Dataset { get; init; }

    public required string Label { get; init; }

    public required string Fields { get; init; }

    public required string ModelVersion { get; init; }

    public required IReadOnlyList<string> Splits { get; init; }

    public required int Worlds { get; init; }

    public required int EvidenceDocuments { get; init; }

    public required int StatementLines { get; init; }

    public required IReadOnlyDictionary<string, IReadOnlyList<ThresholdScore>> Sweeps { get; init; }

    /// <summary>Pairs of evidence of the same transaction, after grouping.</summary>
    public required ValueMetrics Grouping { get; init; }

    /// <summary>Pairs of lines of the same payment, after grouping.</summary>
    public required ValueMetrics LineDuplicates { get; init; }

    /// <summary>(evidence, line) pairs where the line pays the evidence.</summary>
    public required ValueMetrics Payments { get; init; }

    /// <summary>
    /// The payment pairs by kind: <c>single</c>, <c>partial</c> or <c>combined</c> (from the
    /// truth for true pairs, from the match for false ones), as EVALUATION.md asks.
    /// </summary>
    public IReadOnlyDictionary<string, ValueMetrics> PaymentsByKind { get; init; } =
        new Dictionary<string, ValueMetrics>();

    /// <summary>Transactions split over more than one evidence group (would be counted twice).</summary>
    public required int DoubleCounted { get; init; }

    public required int Transactions { get; init; }

    /// <summary>Gross amount of the extra groups, in EUR minor units.</summary>
    public required long DoubleCountedMinor { get; init; }

    public void Write(string datasetDir)
    {
        var dir = Path.Combine(datasetDir, "reports");
        Directory.CreateDirectory(dir);
        var stem = Path.Combine(dir, $"reconciliation-{Label}");
        File.WriteAllBytes(stem + ".json", Json.ToBytes(this));
        File.WriteAllText(stem + ".md", ToMarkdown());
    }

    public string ToMarkdown()
    {
        static string P(double? v) =>
            v is { } x ? (100 * x).ToString("0.00", CultureInfo.InvariantCulture) : "–";
        var sb = new StringBuilder();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"# Reconciliation evaluation: {Label} on {Dataset}"
        );
        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Model `{ModelVersion}`, fields from {Fields}, splits {string.Join(", ", Splits)}: {Worlds} archives, {EvidenceDocuments} invoices and receipts, {StatementLines} statement lines."
        );
        sb.AppendLine();
        sb.AppendLine("| Task | TP | FP | FN | Precision | Recall | F1 |");
        sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
        foreach (
            var (n, m) in (List<(string, ValueMetrics)>)
                [
                    ("evidence of one transaction", Grouping),
                    ("lines of one payment", LineDuplicates),
                    ("line pays evidence", Payments),
                    .. PaymentsByKind.Select(kv =>
                        ($"line pays evidence: {kv.Key} payments", kv.Value)
                    ),
                ]
        )
        {
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"| {n} | {m.Tp} | {m.Fp} | {m.Fn} | {P(m.Precision)} | {P(m.Recall)} | {P(m.F1)} |"
            );
        }

        sb.AppendLine();
        sb.AppendLine(
            CultureInfo.InvariantCulture,
            $"Double counting: {DoubleCounted} of {Transactions} transactions fall into more than one evidence group ({(DoubleCountedMinor / 100m).ToString("0.00", CultureInfo.InvariantCulture)} EUR counted twice)."
        );
        foreach (var (name, sweep) in Sweeps)
        {
            sb.AppendLine();
            sb.AppendLine(
                CultureInfo.InvariantCulture,
                $"## Threshold sweep: {name} (candidate pairs; blocking misses count as FN)"
            );
            sb.AppendLine();
            sb.AppendLine("| Threshold | TP | FP | FN | F1 |");
            sb.AppendLine("|---:|---:|---:|---:|---:|");
            foreach (var s in sweep)
            {
                sb.AppendLine(
                    CultureInfo.InvariantCulture,
                    $"| {s.Threshold.ToString("0.0", CultureInfo.InvariantCulture)} | {s.Tp} | {s.Fp} | {s.Fn} | {P(s.F1)} |"
                );
            }
        }

        return sb.ToString();
    }
}

public sealed record ReconciliationRequest
{
    public required string DatasetDir { get; init; }

    public IReadOnlyList<string> Splits { get; init; } = [];

    /// <summary>Null: the annotation's fields; else ingested documents read by the shipped models.</summary>
    public string? IngestedDir { get; init; }

    public string? ClassifierDir { get; init; }

    public string? ExtractorDir { get; init; }

    public int? Threads { get; init; }
}

/// <summary>Loads archives, fits pair models and scores reconciliation (DESIGN.md §7.8).</summary>
public static class ReconciliationEvaluator
{
    private static readonly HashSet<string> EvidenceClasses = new(StringComparer.Ordinal)
    {
        "invoice",
        "receipt",
    };

    public static List<WorldData> Load(
        ReconciliationRequest request,
        Action<string>? progress = null
    )
    {
        var data = DatasetLabels.Load(request.DatasetDir, request.Splits);
        var payments = Json.ReadJsonLines<PaymentEvent>(
                Path.Combine(request.DatasetDir, "payments.jsonl")
            )
            .ToDictionary(p => p.Id, StringComparer.Ordinal);
        var transactions = Json.ReadJsonLines<EconomicTransaction>(
                Path.Combine(request.DatasetDir, "transactions.jsonl")
            )
            .ToDictionary(t => t.Id, StringComparer.Ordinal);
        ClassifierModel? classifierModel = null;
        ExtractorModel? extractorModel = null;
        try
        {
            DocumentClassifier? classifier = null;
            DocumentExtractor? extractor = null;
            if (request.IngestedDir is not null)
            {
                classifierModel = ClassifierModel.Load(request.ClassifierDir!, useFusion: true);
                classifier = new DocumentClassifier(classifierModel);
                extractorModel = ExtractorModel.Load(request.ExtractorDir!);
                extractor = new DocumentExtractor(extractorModel);
            }

            // Fields and class of every document.
            var read = new ConcurrentDictionary<
                string,
                (string Class, DocumentFields Fields, DocumentFields Truth)
            >(StringComparer.Ordinal);
            var done = 0;
            Parallel.ForEach(
                data.Documents,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = request.Threads ?? Environment.ProcessorCount,
                },
                d =>
                {
                    var truth = Json.Read<DocumentAnnotation>(
                        Path.Combine(request.DatasetDir, "annotations", d.Id + ".json")
                    ).Fields;
                    if (classifier is null)
                    {
                        read[d.Id] = (data.Labels[d.Id].Class, truth, truth);
                    }
                    else
                    {
                        var doc = Json.Read<IngestedDocument>(
                            Path.Combine(request.IngestedDir!, d.Id + ".json")
                        );
                        var profile = data.ProfilesByWorld.GetValueOrDefault(d.WorldId);
                        var classified = classifier.Classify(doc, profile);
                        var cls = ExtractionExport.ClosedClass(classified);
                        read[d.Id] = (
                            cls,
                            extractor!
                                .Extract(doc, cls, profile, subtype: classified.Subtype.Value)
                                .Fields,
                            truth
                        );
                    }

                    var n = Interlocked.Increment(ref done);
                    if (n % 200 == 0)
                    {
                        progress?.Invoke($"{n}/{data.Documents.Count} documents");
                    }
                }
            );

            var worlds = new List<WorldData>();
            foreach (
                var w in data
                    .Documents.GroupBy(d => d.WorldId)
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
            )
            {
                var docs = w.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
                var evidence = new List<Evidence>();
                var evidenceTx = new Dictionary<string, IReadOnlySet<string>>(
                    StringComparer.Ordinal
                );
                var lines = new List<StatementEntry>();
                var linePayment = new Dictionary<string, string?>(StringComparer.Ordinal);
                foreach (var d in docs)
                {
                    var (cls, fields, truth) = read[d.Id];
                    if (EvidenceClasses.Contains(cls))
                    {
                        evidence.Add(Evidence.Of(d.Id, fields));
                        evidenceTx[d.Id] = OwnTransactions
                            .Of(d.TransactionIds, transactions)
                            .ToHashSet(StringComparer.Ordinal);
                    }

                    if (cls == "bank_statement")
                    {
                        var truthLines = truth.StatementLines.ToList();
                        var used = new bool[truthLines.Count];
                        foreach (var e in StatementEntry.Of(d.Id, fields))
                        {
                            lines.Add(e);
                            linePayment[e.Id] = Align(e, truthLines, used);
                        }
                    }
                }

                var paymentTx = new Dictionary<string, IReadOnlySet<string>>(
                    StringComparer.Ordinal
                );
                foreach (
                    var p in linePayment.Values.OfType<string>().Distinct(StringComparer.Ordinal)
                )
                {
                    if (payments.TryGetValue(p, out var rec))
                    {
                        paymentTx[p] = rec
                            .Allocations.Select(a => a.TransactionId)
                            .ToHashSet(StringComparer.Ordinal);
                    }
                }

                var gross = new Dictionary<string, Money?>(StringComparer.Ordinal);
                foreach (
                    var t in evidenceTx.Values.SelectMany(x => x).Distinct(StringComparer.Ordinal)
                )
                {
                    gross[t] = transactions.TryGetValue(t, out var tr)
                        ? tr
                            .VatGroups.Select(g => (Money?)g.Gross)
                            .Aggregate((Money?)null, (a, b) => a is null ? b
                                : b is null ? a
                                : a.Value + b.Value)
                        : null;
                }

                worlds.Add(
                    new WorldData
                    {
                        World = w.Key,
                        Evidence = evidence,
                        Lines = lines,
                        EvidenceTransactions = evidenceTx,
                        LinePayment = linePayment,
                        PaymentTransactions = paymentTx,
                        PaymentKinds = paymentTx.Keys.ToDictionary(
                            p => p,
                            p =>
                                payments[p].Kind switch
                                {
                                    Schema.PaymentKind.Partial => "partial",
                                    Schema.PaymentKind.Combined => "combined",
                                    _ => "single",
                                },
                            StringComparer.Ordinal
                        ),
                        TransactionGross = gross,
                    }
                );
            }

            return worlds;
        }
        finally
        {
            classifierModel?.Dispose();
            extractorModel?.Dispose();
        }
    }

    /// <summary>The printed line an extracted line shows: equal amount and date, else equal amount.</summary>
    private static string? Align(StatementEntry e, List<StatementLineFields> truth, bool[] used)
    {
        static Money? A(StatementLineFields s) =>
            s.Amount is FieldValue<Money>.Present p ? p.Value : null;
        static DateOnly? D(StatementLineFields s) =>
            s.BookingDate is FieldValue<DateOnly>.Present p ? p.Value : null;
        foreach (var strict in new[] { true, false })
        {
            for (var i = 0; i < truth.Count; i++)
            {
                if (
                    !used[i]
                    && e.Amount is not null
                    && A(truth[i]) == e.Amount
                    && (!strict || D(truth[i]) == e.Date)
                )
                {
                    used[i] = true;
                    return truth[i].PaymentId;
                }
            }
        }

        return null;
    }

    private static IEnumerable<(IReadOnlyList<string> Levels, bool Match)> EvidencePairs(
        WorldData w
    )
    {
        for (var i = 0; i < w.Evidence.Count; i++)
        {
            for (var j = i + 1; j < w.Evidence.Count; j++)
            {
                if (Reconciler.EvidenceCandidates(w.Evidence[i], w.Evidence[j]))
                {
                    yield return (
                        Reconciler.CompareEvidence(w.Evidence[i], w.Evidence[j]),
                        w.SameTransaction(w.Evidence[i].Id, w.Evidence[j].Id)
                    );
                }
            }
        }
    }

    private static IEnumerable<(IReadOnlyList<string> Levels, bool Match)> LinePairs(WorldData w)
    {
        for (var i = 0; i < w.Lines.Count; i++)
        {
            for (var j = i + 1; j < w.Lines.Count; j++)
            {
                if (Reconciler.LineCandidates(w.Lines[i], w.Lines[j]))
                {
                    yield return (
                        Reconciler.CompareLines(w.Lines[i], w.Lines[j]),
                        w.SamePayment(w.Lines[i].Id, w.Lines[j].Id)
                    );
                }
            }
        }
    }

    private static IEnumerable<(IReadOnlyList<string> Levels, bool Match)> PaymentPairs(WorldData w)
    {
        foreach (var e in w.Evidence)
        {
            foreach (var s in w.Lines)
            {
                if (Reconciler.PaymentCandidates(e, s))
                {
                    yield return (Reconciler.ComparePayment(e, s), w.Pays(e.Id, s.Id));
                }
            }
        }
    }

    public static ReconcilerModel Fit(
        string dataset,
        IReadOnlyList<WorldData> worlds,
        double evidence,
        double lines,
        double payment
    )
    {
        var e = PairModel.Fit(
            Reconciler.EvidenceComparisons,
            worlds.SelectMany(EvidencePairs),
            evidence
        );
        var l = PairModel.Fit(Reconciler.LineComparisons, worlds.SelectMany(LinePairs), lines);
        var p = PairModel.Fit(
            Reconciler.PaymentComparisons,
            worlds.SelectMany(PaymentPairs),
            payment
        );
        var hash = Convert.ToHexStringLower(
            System.Security.Cryptography.SHA256.HashData(
                Json.ToBytes(
                    new
                    {
                        e,
                        l,
                        p,
                    }
                )
            )
        )[..12];
        return new ReconcilerModel
        {
            ModelVersion = "r1-" + hash,
            Dataset = dataset,
            Evidence = e,
            Lines = l,
            Payment = p,
        };
    }

    private static List<ThresholdScore> Sweep(
        PairModel m,
        IEnumerable<(IReadOnlyList<string> Levels, bool Match)> pairs,
        int missed
    )
    {
        var scored = pairs.Select(p => (S: m.Score(p.Levels), p.Match)).ToList();
        var result = new List<ThresholdScore>();
        for (var t = -6.0; t <= 12.0001; t += 1.0)
        {
            var tp = scored.Count(x => x.Match && x.S >= t);
            var fp = scored.Count(x => !x.Match && x.S >= t);
            var fn = scored.Count(x => x.Match && x.S < t) + missed;
            result.Add(new ThresholdScore(Math.Round(t, 1), tp, fp, fn, new Counts(tp, fp, fn).F1));
        }

        return result;
    }

    public static ReconciliationEvaluation Evaluate(
        ReconcilerModel model,
        IReadOnlyList<WorldData> worlds,
        string dataset,
        string label,
        string fields,
        IReadOnlyList<string> splits
    )
    {
        // Matches the blocking misses (true pairs that are never compared).
        int MissedEvidence(WorldData w)
        {
            var n = 0;
            for (var i = 0; i < w.Evidence.Count; i++)
            {
                for (var j = i + 1; j < w.Evidence.Count; j++)
                {
                    n +=
                        w.SameTransaction(w.Evidence[i].Id, w.Evidence[j].Id)
                        && !Reconciler.EvidenceCandidates(w.Evidence[i], w.Evidence[j])
                            ? 1
                            : 0;
                }
            }

            return n;
        }

        int MissedPayments(WorldData w) =>
            w.Evidence.Sum(e =>
                w.Lines.Count(s => w.Pays(e.Id, s.Id) && !Reconciler.PaymentCandidates(e, s))
            );
        int MissedLines(WorldData w)
        {
            var n = 0;
            for (var i = 0; i < w.Lines.Count; i++)
            {
                for (var j = i + 1; j < w.Lines.Count; j++)
                {
                    n +=
                        w.SamePayment(w.Lines[i].Id, w.Lines[j].Id)
                        && !Reconciler.LineCandidates(w.Lines[i], w.Lines[j])
                            ? 1
                            : 0;
                }
            }

            return n;
        }

        var sweeps = new SortedDictionary<string, IReadOnlyList<ThresholdScore>>(
            StringComparer.Ordinal
        )
        {
            ["evidence"] = Sweep(
                model.Evidence,
                worlds.SelectMany(EvidencePairs),
                worlds.Sum(MissedEvidence)
            ),
            ["lines"] = Sweep(model.Lines, worlds.SelectMany(LinePairs), worlds.Sum(MissedLines)),
            ["payment"] = Sweep(
                model.Payment,
                worlds.SelectMany(PaymentPairs),
                worlds.Sum(MissedPayments)
            ),
        };

        Counts grouping = Counts.Zero,
            duplicates = Counts.Zero,
            pays = Counts.Zero;
        int doubleCounted = 0,
            transactions = 0;
        long doubleMinor = 0;
        var byKind = new SortedDictionary<string, Counts>(StringComparer.Ordinal);
        foreach (var w in worlds)
        {
            var r = Reconciler.Run(model, w.Evidence, w.Lines);
            var groupOf = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var g = 0; g < r.EvidenceGroups.Count; g++)
            {
                foreach (var id in r.EvidenceGroups[g])
                {
                    groupOf[id] = g;
                }
            }

            var lineGroupOf = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var g = 0; g < r.LineGroups.Count; g++)
            {
                foreach (var id in r.LineGroups[g])
                {
                    lineGroupOf[id] = g;
                }
            }

            for (var i = 0; i < w.Evidence.Count; i++)
            {
                for (var j = i + 1; j < w.Evidence.Count; j++)
                {
                    var (a, b) = (w.Evidence[i].Id, w.Evidence[j].Id);
                    grouping += Pair(groupOf[a] == groupOf[b], w.SameTransaction(a, b));
                }
            }

            for (var i = 0; i < w.Lines.Count; i++)
            {
                for (var j = i + 1; j < w.Lines.Count; j++)
                {
                    var (a, b) = (w.Lines[i].Id, w.Lines[j].Id);
                    duplicates += Pair(lineGroupOf[a] == lineGroupOf[b], w.SamePayment(a, b));
                }
            }

            var matched = r.Matches.Select(m => (m.EvidenceGroup, m.LineGroup)).ToHashSet();
            foreach (var e in w.Evidence)
            {
                foreach (var s in w.Lines)
                {
                    var predicted = matched.Contains((groupOf[e.Id], lineGroupOf[s.Id]));
                    var truth = w.Pays(e.Id, s.Id);
                    var pair = Pair(predicted, truth);
                    pays += pair;
                    var kind =
                        truth ? w.PaymentKind(s.Id)
                        : predicted
                            ? r
                                .Matches.First(m =>
                                    m.EvidenceGroup == groupOf[e.Id]
                                    && m.LineGroup == lineGroupOf[s.Id]
                                )
                                .Kind switch
                            {
                                MatchKind.Partial => "partial",
                                MatchKind.Combined => "combined",
                                _ => "single",
                            }
                        : null;
                    if (kind is not null)
                    {
                        byKind[kind] = byKind.GetValueOrDefault(kind, Counts.Zero) + pair;
                    }
                }
            }

            // A transaction whose evidence lands in two groups would be booked twice.
            foreach (
                var t in w
                    .EvidenceTransactions.Values.Where(x => x.Count == 1)
                    .SelectMany(x => x)
                    .Distinct(StringComparer.Ordinal)
            )
            {
                transactions++;
                var groups = w
                    .Evidence.Where(e =>
                        w.EvidenceTransactions[e.Id].Count == 1
                        && w.EvidenceTransactions[e.Id].Contains(t)
                    )
                    .Select(e => groupOf[e.Id])
                    .Distinct()
                    .Count();
                if (groups > 1)
                {
                    doubleCounted++;
                    if (
                        w.TransactionGross.GetValueOrDefault(t) is { } m
                        && m.Currency == Currency.Eur
                    )
                    {
                        doubleMinor += (groups - 1) * Math.Abs(m.Minor);
                    }
                }
            }
        }

        return new ReconciliationEvaluation
        {
            Dataset = dataset,
            Label = label,
            Fields = fields,
            ModelVersion = model.ModelVersion,
            Splits = splits,
            Worlds = worlds.Count,
            EvidenceDocuments = worlds.Sum(w => w.Evidence.Count),
            StatementLines = worlds.Sum(w => w.Lines.Count),
            Sweeps = sweeps,
            Grouping = ValueMetrics.Of(grouping),
            LineDuplicates = ValueMetrics.Of(duplicates),
            Payments = ValueMetrics.Of(pays),
            PaymentsByKind = byKind.ToDictionary(
                kv => kv.Key,
                kv => ValueMetrics.Of(kv.Value),
                StringComparer.Ordinal
            ),
            DoubleCounted = doubleCounted,
            Transactions = transactions,
            DoubleCountedMinor = doubleMinor,
        };
    }

    private static Counts Pair(bool predicted, bool truth) =>
        new(predicted && truth ? 1 : 0, predicted && !truth ? 1 : 0, !predicted && truth ? 1 : 0);
}

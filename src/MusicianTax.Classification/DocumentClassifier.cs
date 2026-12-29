using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Classification;

/// <summary>Classifies an ingested document (DESIGN.md §7.4).</summary>
public sealed class DocumentClassifier(ClassifierModel model)
{
    /// <summary>The learned heads, in the order of the fusion input and of the equivalence test.</summary>
    public static readonly IReadOnlyList<string> HeadOrder = ["class", "subtype", "purpose"];

    public const string Unknown = "unknown";

    /// <summary>Below this margin of the raw scores a head asks for review (provisional until Phase 8).</summary>
    public const double ReviewMargin = 0.25;

    private static readonly Dictionary<string, string> DirectionOfSubtype = new(
        StringComparer.Ordinal
    )
    {
        ["invoice_outgoing"] = "income",
        ["credit_note"] = "income",
        ["cancellation"] = "income",
        [Subtypes.CreditNoteIncoming] = "expense",
        ["distribution_statement"] = "income",
        ["performance_contract"] = "income",
        ["teaching_agreement"] = "income",
        ["invoice_incoming"] = "expense",
        ["till_receipt"] = "expense",
        ["taxi_receipt"] = "expense",
        ["hotel_folio"] = "expense",
        ["travel_ticket"] = "expense",
        ["policy_schedule"] = "expense",
        ["premium_notice"] = "expense",
        ["contribution_notice"] = "expense",
        ["account_statement"] = "neutral",
    };

    public ClassifierModel Model => model;

    /// <summary>Raw scores of every learned head (fusion where the model has it).</summary>
    public IReadOnlyDictionary<string, double[]> HeadScores(
        DocumentFeatures features,
        bool linearOnly = false
    )
    {
        var linear = HeadOrder.ToDictionary(
            h => h,
            h => model.Heads[h].Scores(features.Tfidf),
            StringComparer.Ordinal
        );
        if (linearOnly || model.Fusion is not { } fusion)
        {
            return linear;
        }

        var input = FusionInput(linear, features.Dense);
        return HeadOrder.ToDictionary(
            h => h,
            h => fusion.Has(h) ? fusion.Scores(h, input) : linear[h],
            StringComparer.Ordinal
        );
    }

    /// <summary>The fusion input: SVM scores of every head in <see cref="HeadOrder"/>, then the dense features.</summary>
    public static float[] FusionInput(
        IReadOnlyDictionary<string, double[]> linear,
        float[] dense
    ) => [.. HeadOrder.SelectMany(h => linear[h].Select(v => (float)v)), .. dense];

    public DocumentClassification Classify(IngestedDocument doc, UserProfile? profile)
    {
        var features = model.Featurizer.Compute(doc, profile);
        var scores = HeadScores(features);
        var review = new List<string>();
        var explanations = new List<Explanation>();

        var classLabels = model.Heads["class"].Labels;
        var classHead = Head(classLabels, scores["class"], null);
        var cls = classHead.Value;
        var fromEInvoice = false;
        string? fixedSubtype = null;
        if (doc.EInvoice is { } e)
        {
            // An e-invoice says what it is (DESIGN.md §7.4.4, rule 1).
            fromEInvoice = true;
            cls = "invoice";
            fixedSubtype = e.TypeCode switch
            {
                "389" => "credit_note",
                // A credit note names its seller: the user cancels a sale, a supplier credits one.
                "381" => SellerIsUser(e.Fields, profile) switch
                {
                    true => "cancellation",
                    false => Subtypes.CreditNoteIncoming,
                    null => null,
                },
                "384" => "cancellation",
                _ => SellerIsUser(e.Fields, profile) switch
                {
                    true => "invoice_outgoing",
                    false => "invoice_incoming",
                    null => null,
                },
            };
        }

        var subtypeLabels = model.Heads["subtype"].Labels;
        var allowed = model.Spec.SubtypesOfClass.GetValueOrDefault(cls) ?? [];
        if (fromEInvoice && fixedSubtype is null)
        {
            allowed =
                doc.EInvoice!.TypeCode == "381"
                    ? [Subtypes.CreditNoteIncoming, "cancellation"]
                    : ["invoice_incoming", "invoice_outgoing"];
        }

        var subtypeHead = Head(
            subtypeLabels,
            scores["subtype"],
            fixedSubtype is not null ? [fixedSubtype] : allowed
        );
        if (fixedSubtype is not null && !subtypeLabels.Contains(fixedSubtype))
        {
            subtypeHead = subtypeHead with { Value = fixedSubtype };
        }

        var subtype = subtypeHead.Value;
        var similarity = model.Neighbours.Similarity(features.Tfidf, model.Dimension);
        // Bank statements and receipts are the least alike across layouts (party names,
        // dates and amounts), so their classes may have a lower threshold (D47).
        var threshold = model.Spec.OutOfScope.ThresholdFor(cls);
        // Every in-scope document is about money: a page without a single amount is not
        // one, however close its words are to the training documents (D41).
        var amounts = DenseFeatures.AmountCount(features.Text);
        var minAmounts = model.Spec.OutOfScope.MinAmounts;
        var outOfScope = !fromEInvoice && (similarity < threshold || amounts < minAmounts);

        DirectionResult direction;
        var invoiceLike = subtype is "invoice_incoming" or "invoice_outgoing";
        if (invoiceLike && !features.Text.HasProfile)
        {
            direction = new DirectionResult(Unknown, DirectionBasis.None);
            review.Add("no_profile");
        }
        else
        {
            direction = new DirectionResult(
                DirectionOfSubtype.GetValueOrDefault(subtype, Unknown),
                invoiceLike ? DirectionBasis.Profile : DirectionBasis.Subtype
            );
        }

        HeadResult? purpose = null;
        // Out-of-scope documents keep their best guesses (flagged for review), so that the
        // closed-set heads can be scored on every document.
        if (cls != "bank_statement")
        {
            purpose = Head(model.Heads["purpose"].Labels, scores["purpose"], null);
        }

        // A purchase of goods that are commonly used privately too counts only with its
        // business share, which no document prints: it is classified as mixed and flagged,
        // whatever the head guessed from the issuer and the layout (D48).
        var expenseSide = direction.Value == "expense" || subtype == "invoice_incoming";
        var mixedUseGoods =
            purpose is not null && expenseSide ? MixedUseGoods.Find(features.Text.Words) : null;
        if (mixedUseGoods is not null && purpose!.Value != "mixed")
        {
            purpose = purpose with { Value = "mixed" };
        }

        if (expenseSide && purpose?.Value == "mixed")
        {
            review.Add(MixedUseGoods.ReviewReason);
        }

        var vat = VatRules.Detect(features.Text.Words);
        if (outOfScope)
        {
            review.Add("out_of_scope");
        }

        if (!fromEInvoice && classHead.Margin < ReviewMargin)
        {
            review.Add("low_margin:class");
        }

        if (fixedSubtype is null && subtypeHead.Margin < ReviewMargin)
        {
            review.Add("low_margin:subtype");
        }

        if (purpose is not null && purpose.Margin < ReviewMargin && mixedUseGoods is null)
        {
            review.Add("low_margin:purpose");
        }

        if (vat.Value != VatRules.None)
        {
            review.Add("vat_statement:" + vat.Value);
        }

        if (doc.Discrepancies.Count > 0)
        {
            review.Add("einvoice_discrepancies");
        }

        foreach (
            var (head, value) in new[]
            {
                ("class", classHead.Value),
                ("subtype", subtype),
                ("purpose", purpose?.Value),
            }
        )
        {
            if (value is null)
            {
                continue;
            }

            if (head == "purpose" && mixedUseGoods is not null)
            {
                explanations.Add(
                    new Explanation(head, value, [new Contribution("rule:" + mixedUseGoods, 1)])
                );
                continue;
            }

            var linear = model.Heads[head];
            var index = IndexOf(linear.Labels, value);
            if (index >= 0)
            {
                explanations.Add(
                    new Explanation(
                        head,
                        value,
                        [
                            .. linear
                                .Top(features.Tfidf, index, 5)
                                .Where(t => t.Weight > 0)
                                .Select(t => new Contribution(
                                    model.Featurizer.Vectorizer.TermName(t.Index),
                                    Math.Round(t.Weight, 4)
                                )),
                        ]
                    )
                );
            }
        }

        return new DocumentClassification
        {
            ModelVersion = model.Spec.ModelVersion,
            SourceSha256 = doc.SourceSha256,
            Class = outOfScope ? Unknown : cls,
            ClassHead = classHead,
            Subtype = subtypeHead,
            Direction = direction,
            Purpose = purpose,
            PrintedVatTreatment = vat,
            OutOfScope = new OutOfScopeResult(
                Math.Round(similarity, 6),
                threshold,
                outOfScope,
                amounts,
                minAmounts
            ),
            FromEInvoice = fromEInvoice,
            Explanations = explanations,
            Review = review,
        };
    }

    private static int IndexOf(IReadOnlyList<string> labels, string value)
    {
        for (var i = 0; i < labels.Count; i++)
        {
            if (labels[i] == value)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The best label (among <paramref name="allowed"/>, if given) and every score, best first.</summary>
    internal static HeadResult Head(
        IReadOnlyList<string> labels,
        double[] scores,
        IReadOnlyCollection<string>? allowed
    )
    {
        var order = Enumerable
            .Range(0, labels.Count)
            .OrderByDescending(i => scores[i])
            .ThenBy(i => labels[i], StringComparer.Ordinal)
            .ToList();
        var candidates = order
            .Where(i => allowed is null || allowed.Count == 0 || allowed.Contains(labels[i]))
            .ToList();
        if (candidates.Count == 0)
        {
            candidates = order;
        }

        var best = candidates[0];
        var margin =
            candidates.Count > 1 ? scores[best] - scores[candidates[1]] : double.PositiveInfinity;
        return new HeadResult
        {
            Value = labels[best],
            Scores = [.. order.Select(i => new ScoredValue(labels[i], Math.Round(scores[i], 6)))],
            Margin = double.IsPositiveInfinity(margin) ? 1e6 : Math.Round(margin, 6),
        };
    }

    /// <summary>Whether the seller of an e-invoice is the user (null: cannot tell).</summary>
    internal static bool? SellerIsUser(DocumentFields fields, UserProfile? profile)
    {
        if (profile is null)
        {
            return null;
        }

        static string Key(string s) =>
            new([.. s.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant)]);
        var names = profile.Names.Select(Key).ToHashSet(StringComparer.Ordinal);
        var ids = profile
            .VatIds.Concat(profile.TaxNumbers)
            .Concat(profile.Ibans)
            .Select(Key)
            .ToHashSet(StringComparer.Ordinal);
        bool Is(FieldValue<string> f, HashSet<string> set) =>
            f is FieldValue<string>.Present p && set.Contains(Key(p.Value));
        if (
            Is(fields.IssuerName, names)
            || Is(fields.IssuerVatId, ids)
            || Is(fields.IssuerTaxNumber, ids)
            || Is(fields.IssuerIban, ids)
        )
        {
            return true;
        }

        return Is(fields.RecipientName, names) ? false : null;
    }
}

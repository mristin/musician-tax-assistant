using System.Globalization;
using MusicianTax.Rendering.Families;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Rendering;

/// <summary>
/// Builds annotations from tagged draw operations: tokens with exact boxes from font
/// metrics, entities, label relations and document-truth field states. Nothing is read back
/// from rendered files.
/// </summary>
public static class AnnotationBuilder
{
    /// <summary>Tokens of a layout (native geometry), in drawing order.</summary>
    public static List<TokenAnnotation> Tokens(Layout layout, FontRegistry fonts, string docId)
    {
        var tokens = new List<TokenAnnotation>();
        var perPage = new Dictionary<int, int>();
        foreach (var op in layout.Ops.OfType<TextOp>())
        {
            var page = layout.Pages[op.Page - 1];
            var (ascent, descent) = fonts.Metrics(op.Font);
            var top = op.Baseline - (ascent * op.Size);
            var bottom = op.Baseline + (descent * op.Size);
            var text = op.Text;
            var start = 0;
            while (start < text.Length)
            {
                while (start < text.Length && text[start] == ' ')
                {
                    start++;
                }

                if (start >= text.Length)
                {
                    break;
                }

                var end = text.IndexOf(' ', start);
                if (end < 0)
                {
                    end = text.Length;
                }

                var x0 = op.X + fonts.Measure(text[..start], op.Font, op.Size);
                var x1 = op.X + fonts.Measure(text[..end], op.Font, op.Size);
                var index = perPage.GetValueOrDefault(op.Page);
                perPage[op.Page] = index + 1;
                var box = new BBox(
                    x0 / page.Width,
                    top / page.Height,
                    x1 / page.Width,
                    bottom / page.Height
                ).Rounded();
                tokens.Add(
                    new TokenAnnotation
                    {
                        Id = $"{docId}:p{op.Page}:t{index}",
                        Page = op.Page,
                        Text = text[start..end],
                        Box = box,
                        Role = op.Tag.Role,
                        FieldPath = op.Tag.FieldPath,
                        IsSyntheticMarker = op.Tag.Role == TokenRole.Marker,
                    }
                );
                start = end;
            }
        }

        return tokens;
    }

    /// <summary>Group consecutive tokens with the same page, role and field path into entities.</summary>
    public static (
        List<TokenAnnotation> Tokens,
        List<EntityAnnotation> Entities,
        List<RelationAnnotation> Relations
    ) Entities(IReadOnlyList<TokenAnnotation> tokens, string docId)
    {
        var outTokens = new List<TokenAnnotation>(tokens.Count);
        var entities = new List<EntityAnnotation>();
        var i = 0;
        while (i < tokens.Count)
        {
            var t = tokens[i];
            if (t.FieldPath is null)
            {
                outTokens.Add(t);
                i++;
                continue;
            }

            var j = i + 1;
            while (
                j < tokens.Count
                && tokens[j].Page == t.Page
                && tokens[j].FieldPath == t.FieldPath
                && tokens[j].Role == t.Role
            )
            {
                j++;
            }

            var group = tokens.Skip(i).Take(j - i).ToList();
            var entityId = $"{docId}:e{entities.Count}";
            entities.Add(
                new EntityAnnotation
                {
                    Id = entityId,
                    FieldPath = t.FieldPath,
                    Role = t.Role,
                    Page = t.Page,
                    TokenIds = [.. group.Select(g => g.Id)],
                    VisibleText = string.Join(' ', group.Select(g => g.Text)),
                    Box = BBox.UnionAll(group.Select(g => g.Box)).Rounded(),
                    Visibility = Worst(group.Select(g => g.Visibility)),
                }
            );
            outTokens.AddRange(group.Select(g => g with { EntityId = entityId }));
            i = j;
        }

        // Each label points to the next value entity of the same field on the same page.
        var relations = new List<RelationAnnotation>();
        for (var k = 0; k < entities.Count; k++)
        {
            var e = entities[k];
            if (
                e.Role != TokenRole.Label
                || !e.FieldPath.StartsWith("label:", StringComparison.Ordinal)
            )
            {
                continue;
            }

            var field = e.FieldPath["label:".Length..];
            var value = entities
                .Skip(k + 1)
                .FirstOrDefault(v =>
                    v.Page == e.Page && v.Role == TokenRole.Value && v.FieldPath == field
                )
                ?? entities
                    .Take(k)
                    .LastOrDefault(v =>
                        v.Page == e.Page && v.Role == TokenRole.Value && v.FieldPath == field
                    );
            if (value is not null)
            {
                relations.Add(new RelationAnnotation("label_of", e.Id, value.Id));
            }
        }

        return (outTokens, entities, relations);
    }

    /// <summary>The worst visibility of a group of tokens.</summary>
    public static Visibility Worst(IEnumerable<Visibility> values)
    {
        var worst = Visibility.Visible;
        foreach (var v in values)
        {
            if (Rank(v) > Rank(worst))
            {
                worst = v;
            }
        }

        return worst;
    }

    private static int Rank(Visibility v) =>
        v switch
        {
            Visibility.Visible => 0,
            Visibility.PartiallyClipped => 1,
            Visibility.Degraded => 2,
            _ => 3,
        };

    /// <summary>Build the complete annotation of a document instance.</summary>
    public static DocumentAnnotation Build(
        DocumentSpec spec,
        string docId,
        IReadOnlyList<PageAnnotation> pages,
        IReadOnlyList<TokenAnnotation> tokens,
        IReadOnlyList<string> hardCases
    )
    {
        var (toks, entities, relations) = Entities(tokens, docId);
        var fields = Fields(spec, toks, entities);
        var t = spec.Transaction;
        var inconsistent =
            hardCases.Contains("vat_mismatch") || hardCases.Contains("vat_despite_exemption");
        return new DocumentAnnotation
        {
            DocumentId = docId,
            Class = spec.Class,
            Subtype = spec.Subtype,
            Family = spec.Family,
            Language = spec.Style.Locale.Language,
            TransactionIds = spec.TransactionIds,
            Pages = pages,
            Tokens = toks,
            Entities = entities,
            Relations = relations,
            Fields = fields,
            Rounding =
                t is not null && spec.Class is DocumentClass.Invoice or DocumentClass.Receipt
                    ? t.Rounding
                    : null,
            PricingMode =
                t is not null && spec.Class is DocumentClass.Invoice or DocumentClass.Receipt
                    ? t.PricingMode
                    : null,
            DeliberatelyInconsistent = inconsistent,
            HardCases = [.. hardCases.Order(StringComparer.Ordinal)],
        };
    }

    // ---- Fields -----------------------------------------------------------------------------

    private static readonly HashSet<string> DateFields = new(StringComparer.Ordinal)
    {
        FieldPaths.DocumentDate,
        FieldPaths.ServiceStart,
        FieldPaths.ServiceEnd,
        FieldPaths.DueDate,
        "booking_date",
    };

    /// <summary>Which scalar fields make sense for a document class.</summary>
    public static bool Applicable(DocumentClass c, string field) =>
        c switch
        {
            DocumentClass.Unknown => false,
            DocumentClass.Invoice or DocumentClass.Receipt => field
                is not (
                    FieldPaths.AccountIban
                    or FieldPaths.OpeningBalance
                    or FieldPaths.ClosingBalance
                    or "statement_lines"
                ),
            DocumentClass.BankStatement => field
                is FieldPaths.DocumentNumber
                    or FieldPaths.DocumentDate
                    or FieldPaths.ServiceStart
                    or FieldPaths.ServiceEnd
                    or FieldPaths.IssuerName
                    or FieldPaths.RecipientName
                    or FieldPaths.Currency
                    or FieldPaths.AccountIban
                    or FieldPaths.OpeningBalance
                    or FieldPaths.ClosingBalance
                    or "statement_lines",
            DocumentClass.Contract => field
                is FieldPaths.DocumentNumber
                    or FieldPaths.DocumentDate
                    or FieldPaths.ServiceStart
                    or FieldPaths.ServiceEnd
                    or FieldPaths.IssuerName
                    or FieldPaths.RecipientName
                    or FieldPaths.Currency
                    or FieldPaths.GrossTotal
                    or FieldPaths.VatTreatment
                    or FieldPaths.IssuerVatId
                    or FieldPaths.IssuerTaxNumber,
            DocumentClass.RoyaltyStatement => field
                is FieldPaths.DocumentNumber
                    or FieldPaths.DocumentDate
                    or FieldPaths.ServiceStart
                    or FieldPaths.ServiceEnd
                    or FieldPaths.IssuerName
                    or FieldPaths.RecipientName
                    or FieldPaths.Currency
                    or FieldPaths.GrossTotal
                    or FieldPaths.VatTreatment
                    or "line_items",
            _ => field
                is not (
                    FieldPaths.AccountIban
                    or FieldPaths.OpeningBalance
                    or FieldPaths.ClosingBalance
                    or "statement_lines"
                    or "vat_breakdown"
                    or FieldPaths.NetTotal
                    or FieldPaths.VatTotal
                    or FieldPaths.IssuerVatId
                    or FieldPaths.PaymentReference
                ),
        };

    /// <summary>Document-truth field states from the entities that were drawn.</summary>
    public static DocumentFields Fields(
        DocumentSpec spec,
        IReadOnlyList<TokenAnnotation> tokens,
        IReadOnlyList<EntityAnnotation> entities,
        bool xml = false
    )
    {
        var byPath = entities
            .Where(e => e.Role == TokenRole.Value)
            .GroupBy(e => e.FieldPath, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var fmt = new Formatter(spec.Style.Locale);
        var c = spec.Class;
        var t = spec.Transaction;

        FieldValue<T> F<T>(string path, string applicability, Func<T> value)
        {
            if (!Applicable(c, applicability))
            {
                return FieldValue<T>.NotApplicableValue;
            }

            if (!byPath.TryGetValue(path, out var list))
            {
                return FieldValue<T>.AbsentValue;
            }

            var evidence = list.Where(e => e.Page > 0).Select(e => Evidence(e)).ToList();
            var worst = Worst(list.Select(e => e.Visibility));
            if (worst is Visibility.Clipped or Visibility.Degraded)
            {
                return new FieldValue<T>.Illegible(evidence, worst);
            }

            var v = value();
            var leaf = path.Contains('.', StringComparison.Ordinal)
                ? path[(path.LastIndexOf('.') + 1)..]
                : path;
            if (!xml && v is DateOnly d && DateFields.Contains(leaf) && fmt.IsAmbiguousDate(d))
            {
                return new FieldValue<T>.Ambiguous([
                    new Candidate<T>(v, list[0].VisibleText, evidence),
                    new Candidate<T>(
                        (T)(object)Formatter.Swapped(d),
                        list[0].VisibleText,
                        evidence
                    ),
                ]);
            }

            if (
                path == FieldPaths.GrossTotal
                && byPath.TryGetValue(FieldPaths.GrossTotalAlt, out var alt)
                && typeof(T) == typeof(Money)
            )
            {
                var altValue = AltTotal(t!);
                return new FieldValue<T>.Ambiguous([
                    new Candidate<T>(v, list[0].VisibleText, evidence),
                    new Candidate<T>(
                        (T)(object)altValue,
                        alt[0].VisibleText,
                        [.. alt.Select(Evidence)]
                    ),
                ]);
            }

            return new FieldValue<T>.Present(v, list[0].VisibleText, evidence);
        }

        EvidenceRef Evidence(EntityAnnotation e) => new(e.Page, e.Box, e.TokenIds);

        var issuer = spec.Issuer;
        var lineItems = new List<LineItemFields>();
        if (t is not null && Applicable(c, "line_items"))
        {
            for (var i = 0; i < t.Lines.Count; i++)
            {
                var l = t.Lines[i];
                lineItems.Add(
                    new LineItemFields
                    {
                        Description = F(FieldPaths.Line(i, "description"), "line_items", () =>
                            l.Description
                        ),
                        Quantity = F(FieldPaths.Line(i, "quantity"), "line_items", () =>
                            l.Quantity
                        ),
                        UnitPrice = F(FieldPaths.Line(i, "unit_price"), "line_items", () =>
                            l.UnitPrice
                        ),
                        VatRate = F(FieldPaths.Line(i, "vat_rate"), "line_items", () => l.VatRate),
                        LineTotal = F(FieldPaths.Line(i, "line_total"), "line_items", () =>
                            l.LineTotal
                        ),
                    }
                );
            }
        }

        var vat = new List<VatGroupFields>();
        if (
            t is not null
            && Applicable(c, "vat_breakdown")
            && (
                t.PrintedVatTreatment == PrintedVatTreatment.Standard
                || spec.HardCases.Contains("vat_despite_exemption")
            )
        )
        {
            for (var i = 0; i < t.VatGroups.Count; i++)
            {
                var g = t.VatGroups[i];
                vat.Add(
                    new VatGroupFields
                    {
                        Rate = F(FieldPaths.Vat(i, "rate"), "vat_breakdown", () => g.Rate),
                        Net = F(FieldPaths.Vat(i, "net"), "vat_breakdown", () => g.Net),
                        Vat = F(FieldPaths.Vat(i, "vat"), "vat_breakdown", () => g.Vat),
                        Gross = F(FieldPaths.Vat(i, "gross"), "vat_breakdown", () => g.Gross),
                    }
                );
            }
        }

        var statementLines = new List<StatementLineFields>();
        if (Applicable(c, "statement_lines"))
        {
            for (var i = 0; i < spec.StatementPayments.Count; i++)
            {
                var p = spec.StatementPayments[i];
                statementLines.Add(
                    new StatementLineFields
                    {
                        PaymentId = p.Id,
                        BookingDate = F(
                            FieldPaths.Statement(i, "booking_date"),
                            "statement_lines",
                            () => p.Date!.Value
                        ),
                        Counterparty = F(
                            FieldPaths.Statement(i, "counterparty"),
                            "statement_lines",
                            () => Parts.Counterparty(spec, p)
                        ),
                        Reference = F(FieldPaths.Statement(i, "reference"), "statement_lines", () =>
                            p.Reference
                        ),
                        Amount = F(FieldPaths.Statement(i, "amount"), "statement_lines", () =>
                            p.Amount
                        ),
                    }
                );
            }
        }

        return new DocumentFields
        {
            DocumentNumber = F(FieldPaths.DocumentNumber, FieldPaths.DocumentNumber, () =>
                spec.DocumentNumber!
            ),
            DocumentDate = F(FieldPaths.DocumentDate, FieldPaths.DocumentDate, () =>
                spec.DocumentDate
            ),
            ServicePeriodStart = F(FieldPaths.ServiceStart, FieldPaths.ServiceStart, () =>
                spec.Class == DocumentClass.BankStatement
                    ? spec.PeriodStart!.Value
                    : t!.ServiceStart
            ),
            ServicePeriodEnd = F(FieldPaths.ServiceEnd, FieldPaths.ServiceEnd, () =>
                spec.Class == DocumentClass.BankStatement ? spec.PeriodEnd!.Value : t!.ServiceEnd
            ),
            DueDate = F(FieldPaths.DueDate, FieldPaths.DueDate, () => t!.DueDate!.Value),
            IssuerName = F(FieldPaths.IssuerName, FieldPaths.IssuerName, () => issuer.Name),
            IssuerVatId = F(FieldPaths.IssuerVatId, FieldPaths.IssuerVatId, () => issuer.VatId!),
            IssuerTaxNumber = F(FieldPaths.IssuerTaxNumber, FieldPaths.IssuerTaxNumber, () =>
                issuer.TaxNumber!
            ),
            IssuerIban = F(FieldPaths.IssuerIban, FieldPaths.IssuerIban, () =>
                issuer.Account!.Iban
            ),
            RecipientName = F(FieldPaths.RecipientName, FieldPaths.RecipientName, () =>
                spec.Recipient.Name
            ),
            Currency = F(FieldPaths.Currency, FieldPaths.Currency, () => spec.Currency.Code),
            NetTotal = F(FieldPaths.NetTotal, FieldPaths.NetTotal, () => t!.NetTotal),
            VatTotal = F(FieldPaths.VatTotal, FieldPaths.VatTotal, () =>
                spec.PrintedVatTotal ?? t!.VatTotal
            ),
            GrossTotal = F(FieldPaths.GrossTotal, FieldPaths.GrossTotal, () => t!.GrossTotal),
            PrintedVatTreatment = F(FieldPaths.VatTreatment, FieldPaths.VatTreatment, () =>
                Labels.TreatmentKey(t!.PrintedVatTreatment)
            ),
            PaymentReference = F(FieldPaths.PaymentReference, FieldPaths.PaymentReference, () =>
                t!.Number!
            ),
            LineItems = lineItems,
            VatBreakdown = vat,
            AccountIban = F(FieldPaths.AccountIban, FieldPaths.AccountIban, () =>
                spec.AccountIban!
            ),
            OpeningBalance = F(FieldPaths.OpeningBalance, FieldPaths.OpeningBalance, () =>
                spec.OpeningBalance!.Value
            ),
            ClosingBalance = F(FieldPaths.ClosingBalance, FieldPaths.ClosingBalance, () =>
                Parts.ClosingBalance(spec)
            ),
            StatementLines = statementLines,
        };
    }

    /// <summary>
    /// The annotation of an XML-only e-invoice: no pages or tokens; fields carry the text of
    /// the XML element as visible text and no evidence.
    /// </summary>
    public static DocumentAnnotation BuildXml(
        DocumentSpec spec,
        string docId,
        IReadOnlyDictionary<string, string> values
    )
    {
        var entities = values
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(
                (kv, i) =>
                    new EntityAnnotation
                    {
                        Id = $"{docId}:x{i}",
                        FieldPath = kv.Key,
                        Role = TokenRole.Value,
                        Page = 0,
                        TokenIds = [],
                        VisibleText = kv.Value,
                        Box = new BBox(0, 0, 0, 0),
                    }
            )
            .ToList();
        var t = spec.Transaction!;
        return new DocumentAnnotation
        {
            DocumentId = docId,
            Class = spec.Class,
            Subtype = spec.Subtype,
            Family = spec.Family,
            Language = spec.Style.Locale.Language,
            TransactionIds = spec.TransactionIds,
            Pages = [],
            Tokens = [],
            Entities = [],
            Relations = [],
            Fields = Fields(spec with { PrintedVatTotal = null }, [], entities, xml: true),
            Rounding = t.Rounding,
            PricingMode = t.PricingMode,
        };
    }

    /// <summary>The value printed as the second, unclearly labelled total.</summary>
    public static Money AltTotal(EconomicTransaction t) =>
        t.NetTotal == t.GrossTotal
            ? t.GrossTotal - new Money(t.GrossTotal.Minor / 10, t.Currency)
            : t.NetTotal;

    /// <summary>Format a double for reports (invariant).</summary>
    internal static string F3(double v) => v.ToString("F3", CultureInfo.InvariantCulture);
}

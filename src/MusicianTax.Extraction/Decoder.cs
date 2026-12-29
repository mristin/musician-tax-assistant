using MusicianTax.Classification;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>Words that together show one value, with the tag they were given.</summary>
public sealed record Entity(
    string Tag,
    IReadOnlyList<int> Nodes,
    IReadOnlyList<string> WordIds,
    string Text,
    double Score,
    int Page,
    BBox Box,
    double RowY
);

/// <summary>The decoded fields with their raw scores and review reasons.</summary>
public sealed record DecodedFields(
    DocumentFields Fields,
    IReadOnlyDictionary<string, double> Scores,
    IReadOnlyList<string> Review,
    IReadOnlyDictionary<string, IReadOnlyList<ValueCandidate>> Alternatives
);

/// <summary>
/// Turns per-word tag probabilities into fields (DESIGN.md §7.5.5): entities, header
/// fields with their states, and table rows.
/// </summary>
public static class Decoder
{
    /// <summary>A second candidate with at least this share of the best score makes a field ambiguous.</summary>
    public const double AmbiguityRatio = 0.8;

    /// <summary>Line neighbours with a gap below this many word heights join one entity.</summary>
    public const double JoinGap = 1.5;

    /// <summary>Present values scoring below this are listed for review.</summary>
    public const double ReviewScore = 0.6;

    /// <param name="graph">The word graph.</param>
    /// <param name="probabilities">Tag probabilities, row-major [nodes × tags].</param>
    /// <param name="edgeProbabilities">Optional [edges × 2]: same entity, same row.</param>
    /// <param name="words">All ingested words (for the VAT statement rule).</param>
    /// <param name="applicable">Fields that apply to the class; null: all.</param>
    public static DecodedFields Decode(
        WordGraph graph,
        float[] probabilities,
        float[]? edgeProbabilities,
        IReadOnlyList<IngestedWord> words,
        IReadOnlySet<string>? applicable
    )
    {
        var entities = Entities(graph, probabilities, edgeProbabilities);
        var currency = DocumentCurrency(graph);
        var scores = new SortedDictionary<string, double>(StringComparer.Ordinal);
        var review = new List<string>();
        var alternatives = new SortedDictionary<string, IReadOnlyList<ValueCandidate>>(
            StringComparer.Ordinal
        );
        bool Applies(string field) => applicable is null || applicable.Contains(field);

        FieldValue<T> Header<T>(string tag, Func<string, IReadOnlyList<T>> parse)
        {
            var mine = entities.Where(e => e.Tag == tag).ToList();
            if (!Applies(tag))
            {
                if (mine.Any(e => e.Score >= ReviewScore))
                {
                    review.Add($"not_applicable_value_found:{tag}");
                }

                return FieldValue<T>.NotApplicableValue;
            }

            var value = Choose(mine, parse, out var score, out var all);
            if (all.Count > 0)
            {
                alternatives[tag] = all;
            }

            if (value is FieldValue<T>.Present)
            {
                scores[tag] = Math.Round(score, 6);
                if (score < ReviewScore)
                {
                    review.Add($"low_score:{tag}");
                }
            }
            else if (value is FieldValue<T>.Ambiguous)
            {
                review.Add($"ambiguous:{tag}");
            }
            else if (value is FieldValue<T>.Illegible)
            {
                review.Add($"illegible:{tag}");
            }

            return value;
        }

        IReadOnlyList<string> Text(string s) => ValueParsers.TextOf(s) is { } t ? [t] : [];
        IReadOnlyList<Money> Amount(string s) =>
            ValueParsers.Amount(s, currency) is { } m ? [m] : [];
        IReadOnlyList<string> Iban(string s) => ValueParsers.IbanOf(s) is { } t ? [t] : [];

        var vat = VatRules.Detect(words);
        FieldValue<string> printedVat;
        if (vat.Value == VatRules.None)
        {
            printedVat = Applies("printed_vat_treatment")
                ? FieldValue<string>.AbsentValue
                : FieldValue<string>.NotApplicableValue;
        }
        else
        {
            var ids = vat.Evidence.ToHashSet(StringComparer.Ordinal);
            var shown = words.Where(w => ids.Contains(w.Id)).ToList();
            printedVat = new FieldValue<string>.Present(
                vat.Value,
                string.Join(' ', shown.Select(w => w.Text)),
                Evidence(shown)
            );
        }

        var fields = new DocumentFields
        {
            DocumentNumber = Header("document_number", Text),
            DocumentDate = Header("document_date", ValueParsers.Dates),
            ServicePeriodStart = Header("service_period_start", ValueParsers.Dates),
            ServicePeriodEnd = Header("service_period_end", ValueParsers.Dates),
            DueDate = Header("due_date", ValueParsers.Dates),
            IssuerName = Header("issuer_name", Text),
            IssuerVatId = Header<string>("issuer_vat_id", s =>
                ValueParsers.VatIdOf(s) is { } t ? [t] : []
            ),
            IssuerTaxNumber = Header<string>("issuer_tax_number", s =>
                ValueParsers.TaxNumberOf(s) is { } t ? [t] : []
            ),
            IssuerIban = Header("issuer_iban", Iban),
            RecipientName = Header("recipient_name", Text),
            Currency = Applies("currency")
                ? FieldValue<string>.AbsentValue
                : FieldValue<string>.NotApplicableValue,
            NetTotal = Header("net_total", Amount),
            VatTotal = Header("vat_total", Amount),
            GrossTotal = Header("gross_total", Amount),
            PrintedVatTreatment = printedVat,
            PaymentReference = Header("payment_reference", Text),
            AccountIban = Header("account_iban", Iban),
            OpeningBalance = Header("opening_balance", Amount),
            ClosingBalance = Header("closing_balance", Amount),
            LineItems = Applies("line_items")
                ?
                [
                    .. Rows(entities, "line_items")
                        .Select(r => new LineItemFields
                        {
                            Description = Cell(r, "description", Text, join: true),
                            Quantity = Cell<decimal>(r, "quantity", s =>
                                ValueParsers.Number(s) is { } d ? [d] : []
                            ),
                            UnitPrice = Cell<decimal>(r, "unit_price", s =>
                                ValueParsers.Number(s) is { } d ? [d] : []
                            ),
                            VatRate = Cell<decimal>(r, "vat_rate", s =>
                                ValueParsers.Rate(s) is { } d ? [d] : []
                            ),
                            LineTotal = Cell(r, "line_total", Amount),
                        }),
                ]
                : [],
            VatBreakdown = Applies("vat_breakdown")
                ?
                [
                    .. Rows(entities, "vat_breakdown")
                        .Select(r =>
                        {
                            var net = Cell(r, "net", Amount);
                            var vat = Cell(r, "vat", Amount);
                            var rate = Cell<decimal>(r, "rate", s =>
                                ValueParsers.Rate(s) is { } d ? [d] : []
                            );
                            if (
                                rate is FieldValue<decimal>.Absent
                                && net is FieldValue<Money>.Present n
                                && vat is FieldValue<Money>.Present v
                                && PrintedRowRate(graph, r.Anchor, n.Value, v.Value) is { } found
                            )
                            {
                                rate = found;
                                review.Add("rate_from_row:vat_breakdown");
                            }

                            return new VatGroupFields
                            {
                                Rate = rate,
                                Net = net,
                                Vat = vat,
                                Gross = Cell(r, "gross", Amount),
                            };
                        }),
                ]
                : [],
            StatementLines = Applies("statement_lines")
                ?
                [
                    .. Rows(entities, "statement_lines")
                        .Select(r => new StatementLineFields
                        {
                            PaymentId = "",
                            BookingDate = Cell(r, "booking_date", ValueParsers.Dates),
                            Counterparty = Cell(r, "counterparty", Text, join: true),
                            Reference = Cell(r, "reference", Text, join: true),
                            Amount = Cell(r, "amount", Amount),
                        }),
                ]
                : [],
        };
        return new DecodedFields(fields, scores, review, alternatives);
    }

    /// <summary>Groups tagged words into entities.</summary>
    public static List<Entity> Entities(
        WordGraph graph,
        float[] probabilities,
        float[]? edgeProbabilities
    )
    {
        var n = graph.Count;
        var tagCount = Tags.All.Count;
        var tag = new int[n];
        var prob = new double[n];
        for (var i = 0; i < n; i++)
        {
            var best = 0;
            for (var t = 1; t < tagCount; t++)
            {
                if (probabilities[i * tagCount + t] > probabilities[i * tagCount + best])
                {
                    best = t;
                }
            }

            tag[i] = best;
            prob[i] = probabilities[i * tagCount + best];
        }

        var parent = Enumerable.Range(0, n).ToArray();
        int Find(int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }

            return i;
        }

        void Union(int a, int b)
        {
            var ra = Find(a);
            var rb = Find(b);
            if (ra != rb)
            {
                parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
            }
        }

        if (edgeProbabilities is null)
        {
            foreach (var line in graph.Lines)
            {
                for (var k = 1; k < line.Length; k++)
                {
                    var a = line[k - 1];
                    var b = line[k];
                    if (tag[a] == 0 || tag[a] != tag[b])
                    {
                        continue;
                    }

                    var ba = graph.Words[a].Box;
                    var bb = graph.Words[b].Box;
                    var h = Math.Max(ba.Height, bb.Height);
                    if (bb.X0 - ba.X1 < JoinGap * h)
                    {
                        Union(a, b);
                    }
                }
            }
        }
        else
        {
            for (var e = 0; e < graph.EdgeFrom.Length; e++)
            {
                var a = graph.EdgeFrom[e];
                var b = graph.EdgeTo[e];
                if (tag[a] != 0 && tag[a] == tag[b] && edgeProbabilities[e * 2] > 0.5f)
                {
                    Union(a, b);
                }
            }
        }

        var groups = new SortedDictionary<int, List<int>>();
        for (var i = 0; i < n; i++)
        {
            if (tag[i] == 0)
            {
                continue;
            }

            var r = Find(i);
            if (!groups.TryGetValue(r, out var g))
            {
                g = [];
                groups[r] = g;
            }

            g.Add(i);
        }

        var result = new List<Entity>();
        foreach (var g in groups.Values)
        {
            var nodes = g.OrderBy(i => graph.Words[i].Page)
                .ThenBy(i => graph.LineOf[i])
                .ThenBy(i => graph.PositionInLine[i])
                .ToList();
            var page = graph.Words[nodes[0]].Page;
            var onPage = nodes.Where(i => graph.Words[i].Page == page).ToList();
            result.Add(
                new Entity(
                    Tags.Names[tag[nodes[0]]],
                    nodes,
                    [.. nodes.Select(i => graph.Words[i].Id)],
                    string.Join(' ', nodes.Select(i => graph.Words[i].Text)),
                    nodes.Average(i => prob[i]),
                    page,
                    BBox.UnionAll(onPage.Select(i => graph.Words[i].Box)),
                    onPage.Average(i => graph.RowY[i])
                )
            );
        }

        return result;
    }

    private static FieldValue<T> Choose<T>(
        List<Entity> candidates,
        Func<string, IReadOnlyList<T>> parse,
        out double score,
        out List<ValueCandidate> all
    )
    {
        score = 0;
        all = [];
        if (candidates.Count == 0)
        {
            return FieldValue<T>.AbsentValue;
        }

        var parsed = new List<(Entity E, T Value)>();
        foreach (
            var e in candidates
                .OrderByDescending(c => c.Score)
                .ThenBy(c => c.Page)
                .ThenBy(c => c.Box.Y0)
        )
        {
            foreach (var v in parse(e.Text))
            {
                parsed.Add((e, v));
            }
        }

        foreach (var (e, v) in parsed)
        {
            all.Add(
                new ValueCandidate(
                    System.Text.Json.JsonSerializer.SerializeToNode(v, Json.Compact)!,
                    e.Text,
                    Math.Round(e.Score, 6),
                    [Evidence(e)]
                )
            );
        }

        if (parsed.Count == 0)
        {
            var worst = candidates.OrderByDescending(c => c.Score).First();
            return new FieldValue<T>.Illegible([Evidence(worst)], Visibility.Degraded);
        }

        var best = parsed[0];
        score = best.E.Score;
        var rivals = parsed
            .Where(p =>
                !EqualityComparer<T>.Default.Equals(p.Value, best.Value)
                && p.E.Score >= AmbiguityRatio * best.E.Score
            )
            .ToList();
        if (rivals.Count > 0)
        {
            var distinct = new List<(Entity E, T Value)> { best };
            foreach (var r in rivals)
            {
                if (!distinct.Any(d => EqualityComparer<T>.Default.Equals(d.Value, r.Value)))
                {
                    distinct.Add(r);
                }
            }

            return new FieldValue<T>.Ambiguous([
                .. distinct.Select(d => new Candidate<T>(d.Value, d.E.Text, [Evidence(d.E)])),
            ]);
        }

        return new FieldValue<T>.Present(best.Value, best.E.Text, [Evidence(best.E)]);
    }

    private sealed record Row(Entity Anchor, Dictionary<string, List<Entity>> Cells);

    private static List<Row> Rows(List<Entity> entities, string table)
    {
        var anchorTag = Tags.Anchors[table];
        var anchors = entities
            .Where(e => e.Tag == anchorTag)
            .OrderBy(e => e.Page)
            .ThenBy(e => e.RowY)
            .ThenBy(e => e.Box.X0)
            .ToList();
        var rows = anchors
            .Select(a => new Row(
                a,
                new Dictionary<string, List<Entity>>(StringComparer.Ordinal)
                {
                    [Tags.ColumnOf(anchorTag)] = [a],
                }
            ))
            .ToList();
        if (rows.Count == 0)
        {
            return rows;
        }

        foreach (var e in entities.Where(e => e.Tag != anchorTag && Tags.TableOf(e.Tag) == table))
        {
            var onPage = rows.Where(r => r.Anchor.Page == e.Page).ToList();
            if (onPage.Count == 0)
            {
                continue;
            }

            // The row whose anchor shares the entity's (deskewed) line; else the nearest
            // anchor above (continuation lines), else the nearest below.
            var h = e.Box.Height;
            Row? row = onPage
                .Where(r =>
                    Math.Abs(r.Anchor.RowY - e.RowY) < 0.5 * Math.Max(h, r.Anchor.Box.Height)
                )
                .MinBy(r => Math.Abs(r.Anchor.RowY - e.RowY));
            row ??= onPage.Where(r => r.Anchor.RowY < e.RowY).MaxBy(r => r.Anchor.RowY);
            row ??= onPage.MinBy(r => r.Anchor.RowY);
            var column = Tags.ColumnOf(e.Tag);
            if (!row!.Cells.TryGetValue(column, out var list))
            {
                list = [];
                row.Cells[column] = list;
            }

            list.Add(e);
        }

        return rows;
    }

    private static FieldValue<T> Cell<T>(
        Row row,
        string column,
        Func<string, IReadOnlyList<T>> parse,
        bool join = false
    )
    {
        if (!row.Cells.TryGetValue(column, out var list) || list.Count == 0)
        {
            return FieldValue<T>.AbsentValue;
        }

        if (join && list.Count > 1)
        {
            var ordered = list.OrderBy(e => e.Page)
                .ThenBy(e => e.Box.Y0)
                .ThenBy(e => e.Box.X0)
                .ToList();
            var text = string.Join(' ', ordered.Select(e => e.Text));
            var values = parse(text);
            if (values.Count == 0)
            {
                return new FieldValue<T>.Illegible(
                    [.. ordered.Select(Evidence)],
                    Visibility.Degraded
                );
            }

            return new FieldValue<T>.Present(values[0], text, [.. ordered.Select(Evidence)]);
        }

        foreach (var e in list.OrderByDescending(e => e.Score))
        {
            var values = parse(e.Text);
            if (values.Count == 1)
            {
                return new FieldValue<T>.Present(values[0], e.Text, [Evidence(e)]);
            }

            if (values.Count > 1)
            {
                return new FieldValue<T>.Ambiguous([
                    .. values.Select(v => new Candidate<T>(v, e.Text, [Evidence(e)])),
                ]);
            }
        }

        if (list.Count > 1)
        {
            // A value wrapped inside a narrow cell ("15." / "November" / "2026") is tagged as
            // several entities, none of which reads alone: read them together, top to bottom.
            var ordered = list.OrderBy(e => e.Page)
                .ThenBy(e => e.Box.Y0)
                .ThenBy(e => e.Box.X0)
                .ToList();
            var text = string.Join(' ', ordered.Select(e => e.Text));
            if (parse(text) is [var value])
            {
                return new FieldValue<T>.Present(value, text, [.. ordered.Select(Evidence)]);
            }
        }

        return new FieldValue<T>.Illegible([Evidence(list[0])], Visibility.Degraded);
    }

    private static EvidenceRef Evidence(Entity e) => new(e.Page, e.Box.Rounded(), e.WordIds);

    /// <summary>
    /// The printed rate of a VAT breakdown row the tagger left untagged: a word, or a word
    /// and the next one ("7", "%"), on the anchor's row that reads as a rate whose VAT on
    /// the row's net is the row's VAT (within a cent of rounding). Null if there is none or
    /// more than one. A row with a deliberately wrong VAT amount matches no rate.
    /// </summary>
    private static FieldValue<decimal>.Present? PrintedRowRate(
        WordGraph g,
        Entity anchor,
        Money net,
        Money vat
    )
    {
        var found = new List<(decimal Rate, string Text, int[] Nodes)>();
        for (var i = 0; i < g.Count; i++)
        {
            var w = g.Words[i];
            var h = Math.Max(w.Box.Y1 - w.Box.Y0, anchor.Box.Height);
            if (w.Page != anchor.Page || Math.Abs(g.RowY[i] - anchor.RowY) >= 0.5 * h)
            {
                continue;
            }

            var next = Enumerable
                .Range(0, g.Count)
                .FirstOrDefault(
                    j =>
                        g.LineOf[j] == g.LineOf[i]
                        && g.PositionInLine[j] == g.PositionInLine[i] + 1,
                    -1
                );
            (string, int[])[] options =
                next >= 0
                    ? [(w.Text, [i]), (w.Text + " " + g.Words[next].Text, [i, next])]
                    : [(w.Text, [i])];
            foreach (var (text, nodes) in options)
            {
                if (
                    ValueParsers.Rate(text) is { } rate
                    && Math.Abs(
                        Math.Round(net.Minor * rate, MidpointRounding.AwayFromZero) - vat.Minor
                    ) <= 1
                    && found.All(f => f.Rate != rate)
                )
                {
                    found.Add((rate, text, nodes));
                }
            }
        }

        if (found.Count != 1)
        {
            return null;
        }

        var (r, t, ns) = found[0];
        return new FieldValue<decimal>.Present(r, t, Evidence([.. ns.Select(n => g.Words[n])]));
    }

    private static IReadOnlyList<EvidenceRef> Evidence(IReadOnlyList<IngestedWord> words) =>
        [
            .. words
                .GroupBy(w => w.Page)
                .Select(g => new EvidenceRef(
                    g.Key,
                    BBox.UnionAll(g.Select(w => w.Box)).Rounded(),
                    [.. g.Select(w => w.Id)]
                )),
        ];

    /// <summary>The currency of the document: the first currency printed, else euro.</summary>
    private static Currency DocumentCurrency(WordGraph graph)
    {
        foreach (var w in graph.Words)
        {
            if (ValueParsers.CurrencyOf(w.Text) is { } c)
            {
                return c;
            }
        }

        return Currency.Eur;
    }
}

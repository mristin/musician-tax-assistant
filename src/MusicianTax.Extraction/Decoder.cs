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
public static partial class Decoder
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
    /// <param name="cls">
    /// The assumed class; if given, names the tagger did not find are read from party
    /// label rows (<see cref="LabelledParties"/>).
    /// </param>
    public static DecodedFields Decode(
        WordGraph graph,
        float[] probabilities,
        float[]? edgeProbabilities,
        IReadOnlyList<IngestedWord> words,
        IReadOnlySet<string>? applicable,
        string? cls = null
    )
    {
        var entities = Entities(graph, probabilities, edgeProbabilities);
        if (cls is not null)
        {
            entities.AddRange(
                LabelledParties(graph, entities, cls, f =>
                    applicable is null || applicable.Contains(f)
                )
            );
        }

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
        // OCR of a degraded page often reads a speck after the amount as a full stop
        // ("466.48."); the amount is read without it.
        IReadOnlyList<Money> Amount(string s) =>
            ValueParsers.Amount(s, currency) is { } m ? [m]
            : s.TrimEnd().EndsWith('.') && ValueParsers.Amount(s.TrimEnd()[..^1], currency) is { } t
                ? [t]
            : [];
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
                ? StatementLines(graph, entities, Amount, review)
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

    /// <summary>
    /// The statement lines: one per amount anchor, unless the anchors form a running balance
    /// (<see cref="RunningBalance"/>).
    /// </summary>
    private static List<StatementLineFields> StatementLines(
        WordGraph graph,
        List<Entity> entities,
        Func<string, IReadOnlyList<Money>> amount,
        List<string> review
    )
    {
        var rows = Rows(entities, "statement_lines");
        var opening = Choose(
            entities.Where(e => e.Tag == "opening_balance").ToList(),
            amount,
            out _,
            out _
        );
        var balance = RunningBalance(
            graph,
            rows,
            amount,
            opening is FieldValue<Money>.Present o ? o.Value : null
        );
        if (balance is not null)
        {
            review.Add("amount_from_balance:statement_lines");
        }

        return
        [
            .. (
                balance?.Lines ?? [.. rows.Select(r => (Row: r, Amount: (FieldValue<Money>?)null))]
            ).Select(x => new StatementLineFields
            {
                PaymentId = "",
                BookingDate = Cell(x.Row, "booking_date", Repeated(ValueParsers.Dates)),
                Counterparty = Cell(x.Row, "counterparty", Text, join: true),
                Reference = Cell(x.Row, "reference", Text, join: true),
                Amount = x.Amount ?? Cell(x.Row, "amount", amount),
            }),
        ];

        static IReadOnlyList<string> Text(string s) => ValueParsers.TextOf(s) is { } t ? [t] : [];
    }

    private sealed record BalanceLines(List<(Row Row, FieldValue<Money>? Amount)> Lines);

    /// <summary>
    /// A statement with a running balance column: when the amounts tagged on consecutive
    /// printed lines differ by an amount printed on the later line (for at least
    /// <see cref="BalanceShare"/> of them), the tagged column is the balance. Each line then
    /// takes the difference of its balance and the one before (the opening balance for the
    /// first line) as its amount, with the printed amount as evidence; two anchors on one
    /// line become one line. Null if the anchors do not form a running balance, and the
    /// lines are read as tagged.
    /// </summary>
    private static BalanceLines? RunningBalance(
        WordGraph graph,
        List<Row> rows,
        Func<string, IReadOnlyList<Money>> amount,
        Money? opening
    )
    {
        // Printed lines: anchors on one page and one (deskewed) line.
        var lines = new List<List<Row>>();
        foreach (var r in rows)
        {
            var last = lines.Count > 0 ? lines[^1][0].Anchor : null;
            if (
                last is not null
                && last.Page == r.Anchor.Page
                && Math.Abs(last.RowY - r.Anchor.RowY)
                    < 0.5 * Math.Max(last.Box.Height, r.Anchor.Box.Height)
            )
            {
                lines[^1].Add(r);
            }
            else
            {
                lines.Add([r]);
            }
        }

        if (lines.Count < 3)
        {
            return null;
        }

        // Money words printed on each line (with two decimals), by graph node.
        var printed = lines
            .Select(l =>
            {
                var a = l[0].Anchor;
                var found = new List<(int Node, Money Value)>();
                for (var i = 0; i < graph.Count; i++)
                {
                    var w = graph.Words[i];
                    var h = Math.Max(w.Box.Y1 - w.Box.Y0, a.Box.Height);
                    if (
                        w.Page == a.Page
                        && Math.Abs(graph.RowY[i] - a.RowY) < 0.5 * h
                        && TwoDecimals().IsMatch(w.Text.Trim())
                        && amount(w.Text) is [var m]
                    )
                    {
                        found.Add((i, m));
                    }
                }

                return found;
            })
            .ToList();

        // The balance of each line: the rightmost anchor that parses.
        var balances = lines
            .Select(l =>
                l.Select(r => r.Anchor)
                    .OrderByDescending(e => e.Box.X0)
                    .Select(e =>
                        amount(e.Text) is [var m] ? (Entity: e, Value: (Money?)m) : (e, null)
                    )
                    .FirstOrDefault(x => x.Item2 is not null)
            )
            .ToList();

        (int Node, Money Value)? Printed(int k, long diff, Entity balance) =>
            printed[k]
                .Where(p =>
                    !balance.Nodes.Contains(p.Node) && Math.Abs(p.Value.Minor) == Math.Abs(diff)
                )
                .Select(p => ((int, Money)?)p)
                .FirstOrDefault();

        var checks = 0;
        var confirmed = 0;
        for (var k = 1; k < lines.Count; k++)
        {
            if (
                balances[k].Value is not { } b
                || balances[k - 1].Value is not { } p
                || b.Currency != p.Currency
            )
            {
                continue;
            }

            checks++;
            if (b.Minor != p.Minor && Printed(k, b.Minor - p.Minor, balances[k].Entity) is not null)
            {
                confirmed++;
            }
        }

        if (checks < 2 || confirmed < BalanceShare * checks)
        {
            return null;
        }

        var result = new List<(Row, FieldValue<Money>?)>();
        for (var k = 0; k < lines.Count; k++)
        {
            // The row of the line's first anchor keeps the other cells of all its rows.
            var row = lines[k][0];
            foreach (var other in lines[k].Skip(1))
            {
                foreach (var (column, list) in other.Cells)
                {
                    if (column == Tags.ColumnOf(Tags.Anchors["statement_lines"]))
                    {
                        continue;
                    }

                    if (!row.Cells.TryGetValue(column, out var mine))
                    {
                        row.Cells[column] = mine = [];
                    }

                    mine.AddRange(list);
                }
            }

            Money? before = k == 0 ? opening : balances[k - 1].Value;
            FieldValue<Money>? value = new FieldValue<Money>.Illegible([], Visibility.Degraded);
            if (balances[k].Value is { } b && before is { } p && b.Currency == p.Currency)
            {
                var diff = b.Minor - p.Minor;
                if (Printed(k, diff, balances[k].Entity) is var (node, _))
                {
                    var w = graph.Words[node];
                    value = new FieldValue<Money>.Present(
                        new Money(diff, b.Currency),
                        w.Text,
                        [new EvidenceRef(w.Page, w.Box.Rounded(), [w.Id])]
                    );
                }
            }

            result.Add((row, value));
        }

        return new BalanceLines(result);
    }

    /// <summary>Share of consecutive lines whose balances must differ by a printed amount.</summary>
    public const double BalanceShare = 0.6;

    [System.Text.RegularExpressions.GeneratedRegex(
        @"[.,]\d{2}-?$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant
    )]
    private static partial System.Text.RegularExpressions.Regex TwoDecimals();

    /// <summary>
    /// <paramref name="parse"/>, and for a text it cannot read, its space-separated parts
    /// when every part reads: one value if they agree, else all of them (ambiguous). A
    /// statement that prints the booking and the value date side by side ("03.01.2026
    /// 03.01.2026") gives one entity of two dates.
    /// </summary>
    internal static Func<string, IReadOnlyList<T>> Repeated<T>(
        Func<string, IReadOnlyList<T>> parse
    ) =>
        text =>
        {
            var whole = parse(text);
            if (whole.Count > 0)
            {
                return whole;
            }

            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return whole;
            }

            var values = new List<T>();
            foreach (var part in parts)
            {
                if (parse(part) is not [var v])
                {
                    return whole;
                }

                values.Add(v);
            }

            return [.. values.Distinct()];
        };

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

using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Rendering.Families;

/// <summary>Everything a family needs to compose a document.</summary>
public sealed class RenderContext
{
    public RenderContext(DocumentSpec spec, FontRegistry fonts, Rng rng)
    {
        Spec = spec;
        Fonts = fonts;
        Rng = rng;
        Fmt = new Formatter(spec.Style.Locale);
        Font = new FontRef(spec.Style.FontFamily);
    }

    public DocumentSpec Spec { get; }

    public FontRegistry Fonts { get; }

    public Rng Rng { get; }

    public Formatter Fmt { get; }

    /// <summary>The issuer's house font.</summary>
    public FontRef Font { get; }

    public string Accent => Spec.Style.AccentColor;

    public LocaleStyle Locale => Spec.Style.Locale;

    public bool English => Fmt.English;

    public EconomicTransaction Txn =>
        Spec.Transaction ?? throw new InvalidOperationException($"{Spec.Id} has no transaction.");

    public string L(string key) => Labels.Get(key, Locale);

    public bool Absent(string field) => Spec.AbsentFields.Contains(field);

    public bool Hard(string name) => Spec.HardCases.Contains(name);

    /// <summary>
    /// Whether VAT amounts are printed: under standard treatment, and on the deliberately
    /// inconsistent documents that print VAT next to a "no VAT" statement.
    /// </summary>
    public bool ShowsVat =>
        Txn.PrintedVatTreatment == PrintedVatTreatment.Standard || Hard("vat_despite_exemption");

    /// <summary>Whether the totals carry a VAT breakdown table.</summary>
    public bool VatTable =>
        Spec.VatTable
        && ShowsVat
        && Spec.PrintedVatTotal is null
        && !Hard("two_totals")
        && !Hard("correction_overlay");

    /// <summary>The (possibly deliberately wrong) VAT total that is printed.</summary>
    public Money PrintedVat => Spec.PrintedVatTotal ?? Txn.VatTotal;
}

/// <summary>A layout family: an independent composition of one document class.</summary>
public interface ILayoutFamily
{
    string Name { get; }

    DocumentClass Class { get; }

    Layout Compose(RenderContext ctx);
}

/// <summary>Field path conventions shared by families and the annotation builder.</summary>
public static class FieldPaths
{
    public const string DocumentNumber = "document_number";
    public const string DocumentDate = "document_date";
    public const string ServiceStart = "service_period_start";
    public const string ServiceEnd = "service_period_end";
    public const string DueDate = "due_date";
    public const string IssuerName = "issuer_name";
    public const string IssuerVatId = "issuer_vat_id";
    public const string IssuerTaxNumber = "issuer_tax_number";
    public const string IssuerIban = "issuer_iban";
    public const string RecipientName = "recipient_name";
    public const string Currency = "currency";
    public const string NetTotal = "net_total";
    public const string VatTotal = "vat_total";
    public const string GrossTotal = "gross_total";
    public const string VatTreatment = "printed_vat_treatment";
    public const string PaymentReference = "payment_reference";
    public const string AccountIban = "account_iban";
    public const string OpeningBalance = "opening_balance";
    public const string ClosingBalance = "closing_balance";

    /// <summary>A second, unclearly labelled total (hard case <c>two_totals</c>).</summary>
    public const string GrossTotalAlt = "gross_total#alt";

    /// <summary>A struck-through printed total (hard case <c>correction_overlay</c>).</summary>
    public const string GrossTotalStruck = "gross_total#struck";

    public static string Line(int i, string field) => $"line_items[{i}].{field}";

    public static string Vat(int i, string field) => $"vat_breakdown[{i}].{field}";

    public static string Statement(int i, string field) => $"statement_lines[{i}].{field}";
}

/// <summary>Reusable pieces that families combine in their own ways.</summary>
public static class Parts
{
    public static string Initials(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => char.IsLetter(w[0]))
            .ToList();
        return words.Count switch
        {
            0 => "M",
            1 => words[0][..1].ToUpperInvariant(),
            _ => (words[0][..1] + words[1][..1]).ToUpperInvariant(),
        };
    }

    public static string AddressLine1(Address a) => $"{a.Street} {a.HouseNumber}";

    public static string AddressLine2(Address a) =>
        a.CountryCode switch
        {
            "GB" => $"{a.City} {a.PostalCode}",
            "US" => $"{a.City}, {a.PostalCode}",
            _ => $"{a.PostalCode} {a.City}",
        };

    public static string? CountryLine(Address a) =>
        a.CountryCode switch
        {
            "GB" => "United Kingdom",
            "US" => "USA",
            "CH" => "Schweiz",
            _ => null,
        };

    /// <summary>Issuer name (tagged), address lines and contact details at the cursor.</summary>
    public static void IssuerBlock(
        Composer c,
        RenderContext ctx,
        double x,
        double size,
        Align align = Align.Left,
        bool nameBold = true,
        bool contact = true
    )
    {
        var issuer = ctx.Spec.Issuer;
        var f = ctx.Font;
        c.Line(
            issuer.Name,
            nameBold ? f.Bold : f,
            size + 2,
            Tag.Value(FieldPaths.IssuerName),
            x,
            ctx.Accent,
            align
        );
        c.Line(AddressLine1(issuer.Address), f, size, null, x, "#333333", align);
        c.Line(AddressLine2(issuer.Address), f, size, null, x, "#333333", align);
        if (CountryLine(issuer.Address) is { } country)
        {
            c.Line(country, f, size, null, x, "#333333", align);
        }

        if (contact)
        {
            if (issuer.Phone is { } phone)
            {
                c.Line(
                    (ctx.English ? "Phone " : "Tel. ") + phone,
                    f,
                    size,
                    null,
                    x,
                    "#333333",
                    align
                );
            }

            if (issuer.Email is { } email)
            {
                c.Line(email, f, size, null, x, "#333333", align);
            }
        }
    }

    /// <summary>A DIN 5008-like address window with a sender line and the recipient.</summary>
    public static void AddressWindow(
        Composer c,
        RenderContext ctx,
        double x,
        double y,
        double size,
        bool senderLine = true
    )
    {
        var f = ctx.Font;
        var saved = c.Y;
        c.Y = y;
        if (senderLine)
        {
            var issuer = ctx.Spec.Issuer;
            var sender =
                $"{issuer.Name} · {AddressLine1(issuer.Address)} · {AddressLine2(issuer.Address)}";
            var senderSize = 6.5;
            while (c.Measure(sender, f, senderSize) > 240 && senderSize > 5)
            {
                senderSize -= 0.25;
            }

            if (c.Measure(sender, f, senderSize) <= 250)
            {
                c.Line(sender, f, senderSize, null, x, "#555555");
                c.Rule(c.Y, x, x + Math.Min(250, c.Measure(sender, f, senderSize)), 0.3, "#777777");
                c.Gap(4);
            }
        }

        RecipientLines(c, ctx, x, size);
        c.Y = Math.Max(saved, c.Y);
    }

    /// <summary>The recipient: name (tagged) and address.</summary>
    public static void RecipientLines(Composer c, RenderContext ctx, double x, double size)
    {
        var r = ctx.Spec.Recipient;
        var f = ctx.Font;
        if (!ctx.Absent(FieldPaths.RecipientName))
        {
            c.Line(r.Name, f, size, Tag.Value(FieldPaths.RecipientName), x);
        }

        c.Line(AddressLine1(r.Address), f, size, null, x);
        c.Line(AddressLine2(r.Address), f, size, null, x);
        if (CountryLine(r.Address) is { } country)
        {
            c.Line(country, f, size, null, x);
        }
    }

    /// <summary>The document title for invoices, credit notes and cancellations.</summary>
    public static string InvoiceTitle(RenderContext ctx) =>
        ctx.Spec.Subtype switch
        {
            "credit_note" => ctx.L("credit_note_title"),
            Subtypes.CreditNoteIncoming => ctx.L("supplier_credit_title"),
            "cancellation" => ctx.L("cancellation_title"),
            _ => ctx.L("invoice_title"),
        };

    /// <summary>The meta fields (number, date, service period, due date) as label/value rows.</summary>
    public static List<(string Label, string Value, string Field)> MetaRows(
        RenderContext ctx,
        string numberLabel = "number",
        bool includeDue = true
    )
    {
        var t = ctx.Spec.Transaction;
        var rows = new List<(string, string, string)>();
        if (ctx.Spec.DocumentNumber is { } number && !ctx.Absent(FieldPaths.DocumentNumber))
        {
            rows.Add((ctx.L(numberLabel), number, FieldPaths.DocumentNumber));
        }

        rows.Add((ctx.L("date"), ctx.Fmt.Date(ctx.Spec.DocumentDate), FieldPaths.DocumentDate));
        if (t is not null && !ctx.Absent("service_period"))
        {
            if (t.ServiceStart == t.ServiceEnd)
            {
                rows.Add(
                    (ctx.L("service_period"), ctx.Fmt.Date(t.ServiceStart), FieldPaths.ServiceStart)
                );
            }
            else
            {
                rows.Add(
                    (ctx.L("service_period"), ctx.Fmt.Date(t.ServiceStart), FieldPaths.ServiceStart)
                );
                rows.Add(("–", ctx.Fmt.Date(t.ServiceEnd), FieldPaths.ServiceEnd));
            }
        }

        if (includeDue && t?.DueDate is { } due && !ctx.Absent(FieldPaths.DueDate))
        {
            rows.Add((ctx.L("due_date"), ctx.Fmt.Date(due), FieldPaths.DueDate));
        }

        return rows;
    }

    /// <summary>The line items as table rows with tagged cells. Column sets: full or compact.</summary>
    public static (List<Column> Columns, List<Cell[]> Rows) ItemsTable(
        RenderContext ctx,
        double width,
        bool compact,
        bool withPosition = true,
        bool withVat = true
    )
    {
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var multiRate = t.VatGroups.Count > 1 && withVat;
        var cols = new List<Column>();
        if (withPosition)
        {
            cols.Add(new Column(ctx.L("position"), 28));
        }

        var qtyW = compact ? 42 : 48;
        var priceW = compact ? 62 : 70;
        var vatW = multiRate ? 42 : 0;
        var amountW = 76;
        var descW = width - cols.Sum(c => c.Width) - qtyW - priceW - vatW - amountW;
        cols.Add(new Column(ctx.L("description"), descW, Align.Left, Wrap: true));
        cols.Add(new Column(ctx.L("quantity"), qtyW, Align.Right));
        cols.Add(new Column(ctx.L("unit_price"), priceW, Align.Right));
        if (multiRate)
        {
            cols.Add(new Column(ctx.L("vat_rate"), vatW, Align.Right));
        }

        cols.Add(new Column(ctx.L("amount"), amountW, Align.Right));
        var rows = new List<Cell[]>();
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            var cells = new List<Cell>();
            if (withPosition)
            {
                cells.Add(
                    new Cell(l.Position.ToString(System.Globalization.CultureInfo.InvariantCulture))
                );
            }

            var desc =
                l.DiscountRate > 0
                    ? $"{l.Description} (-{fmt.Percent(l.DiscountRate)})"
                    : l.Description;
            cells.Add(
                new Cell(
                    l.DiscountRate > 0 ? desc : l.Description,
                    Tag.Value(FieldPaths.Line(i, "description"))
                )
            );
            cells.Add(
                new Cell(fmt.Quantity(l.Quantity), Tag.Value(FieldPaths.Line(i, "quantity")))
            );
            cells.Add(
                new Cell(
                    fmt.UnitPrice(l.UnitPrice, t.Currency),
                    Tag.Value(FieldPaths.Line(i, "unit_price"))
                )
            );
            if (multiRate)
            {
                cells.Add(
                    new Cell(fmt.Percent(l.VatRate), Tag.Value(FieldPaths.Line(i, "vat_rate")))
                );
            }

            cells.Add(
                new Cell(
                    fmt.Money(l.LineTotal, withCurrency: false),
                    Tag.Value(FieldPaths.Line(i, "line_total"))
                )
            );
            rows.Add([.. cells]);
        }

        return (cols, rows);
    }

    /// <summary>The printed running sum of line totals after a number of rows.</summary>
    public static Func<int, string> RunningLineSum(RenderContext ctx) =>
        rows =>
            ctx.Fmt.Money(
                Money.Sum(ctx.Txn.Lines.Take(rows).Select(l => l.LineTotal), ctx.Txn.Currency),
                withCurrency: false
            );

    /// <summary>
    /// The totals block, right-aligned at <paramref name="right"/>: net, VAT per rate, gross,
    /// or for gross pricing the total and the contained VAT. Handles the hard cases
    /// <c>vat_mismatch</c>, <c>two_totals</c> and <c>correction_overlay</c>.
    /// </summary>
    public static void TotalsBlock(
        Composer c,
        RenderContext ctx,
        double labelX,
        double right,
        double size,
        bool boldGross = true,
        string? fill = null
    )
    {
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var f = ctx.Font;
        var lh = Composer.LineHeight(size);
        var showVat = ctx.ShowsVat;
        var table = ctx.VatTable;
        if (table)
        {
            VatBreakdownTable(c, ctx, labelX, right, size);
        }

        var rows = new List<(string Label, string Value, string? Field, bool Bold)>();
        if (t.PricingMode == PricingMode.Net)
        {
            if (showVat || t.DocumentDiscountRate > 0)
            {
                rows.Add((ctx.L("net"), fmt.Money(t.NetTotal), FieldPaths.NetTotal, false));
            }

            if (showVat)
            {
                if (ctx.Spec.PrintedVatTotal is not null)
                {
                    // Deliberately inconsistent: one VAT line with a wrong amount (never "fixed").
                    rows.Add(
                        (
                            $"{ctx.L("vat")} {fmt.Percent(t.VatGroups[0].Rate)}",
                            fmt.Money(ctx.PrintedVat),
                            FieldPaths.VatTotal,
                            false
                        )
                    );
                }
                else if (table)
                {
                    rows.Add((ctx.L("vat"), fmt.Money(t.VatTotal), FieldPaths.VatTotal, false));
                }
                else
                {
                    for (var i = 0; i < t.VatGroups.Count; i++)
                    {
                        var g = t.VatGroups[i];
                        rows.Add(
                            (
                                $"{ctx.L("vat")} {fmt.Percent(g.Rate)}",
                                fmt.Money(g.Vat),
                                t.VatGroups.Count == 1
                                    ? FieldPaths.VatTotal
                                    : FieldPaths.Vat(i, "vat"),
                                false
                            )
                        );
                    }
                }
            }
        }

        var grossLabel =
            ctx.Spec.Class == DocumentClass.Receipt ? ctx.L("total_receipt") : ctx.L("gross");
        rows.Add((grossLabel, fmt.Money(t.GrossTotal), FieldPaths.GrossTotal, boldGross));
        if (t.PricingMode == PricingMode.Gross && showVat)
        {
            if (ctx.Spec.PrintedVatTotal is not null)
            {
                rows.Add(
                    (
                        $"{ctx.L("vat_contained")} {fmt.Percent(t.VatGroups[0].Rate)}",
                        fmt.Money(ctx.PrintedVat),
                        FieldPaths.VatTotal,
                        false
                    )
                );
            }
            else if (table)
            {
                rows.Add(
                    (ctx.L("vat_contained"), fmt.Money(t.VatTotal), FieldPaths.VatTotal, false)
                );
            }
            else
            {
                for (var i = 0; i < t.VatGroups.Count; i++)
                {
                    var g = t.VatGroups[i];
                    rows.Add(
                        (
                            $"{ctx.L("vat_contained")} {fmt.Percent(g.Rate)}",
                            fmt.Money(g.Vat),
                            t.VatGroups.Count == 1 ? FieldPaths.VatTotal : FieldPaths.Vat(i, "vat"),
                            false
                        )
                    );
                }
            }
        }

        if (ctx.Hard("two_totals"))
        {
            rows.Add(
                (
                    ctx.L("second_total"),
                    fmt.Money(
                        t.NetTotal == t.GrossTotal
                            ? t.GrossTotal - new Money(t.GrossTotal.Minor / 10, t.Currency)
                            : t.NetTotal
                    ),
                    FieldPaths.GrossTotalAlt,
                    false
                )
            );
        }

        if (fill is not null)
        {
            c.Rect(labelX - 4, c.Y - 2, right - labelX + 8, (rows.Count * lh) + 4, fill);
        }

        foreach (var (label, value, field, bold) in rows)
        {
            c.EnsureSpace(lh);
            var baseline = c.Y + c.Ascent(f, size);
            var font = bold ? f.Bold : f;
            var labelField = field is null ? null : field.Split('#')[0];
            c.Text(
                labelX,
                baseline,
                label,
                font,
                size,
                labelField is null ? Tag.Static : Tag.Label(labelField)
            );
            if (field == FieldPaths.GrossTotal && ctx.Hard("correction_overlay"))
            {
                // The printed total is struck through and corrected by hand.
                var wrong =
                    t.GrossTotal + new Money(ctx.Rng.Pick([100L, 1000L, -100L, 900L]), t.Currency);
                var wrongText = fmt.Money(wrong);
                var w = c.Text(
                    right,
                    baseline,
                    wrongText,
                    font,
                    size,
                    Tag.Value(FieldPaths.GrossTotalStruck),
                    align: Align.Right
                );
                c.LineSegment(
                    right - w - 1,
                    baseline - (c.Ascent(font, size) * 0.35),
                    right + 1,
                    baseline - (c.Ascent(font, size) * 0.35),
                    0.9,
                    "#1a3fa6"
                );
                c.Y += lh;
                c.EnsureSpace(lh * 1.2);
                var hand = new FontRef("dejavu_serif", FontStyle.Italic);
                c.Text(
                    right,
                    c.Y + c.Ascent(hand, size + 1.5),
                    value,
                    hand,
                    size + 1.5,
                    Tag.Value(FieldPaths.GrossTotal),
                    "#1a3fa6",
                    Align.Right
                );
                c.Y += lh * 1.2;
                c.NoteHardCase("correction_overlay");
                continue;
            }

            c.Text(
                right,
                baseline,
                value,
                font,
                size,
                field is null ? Tag.Static : Tag.Value(field),
                align: Align.Right
            );
            c.Y += lh;
        }

        if (ctx.Hard("two_totals"))
        {
            c.NoteHardCase("two_totals");
        }

        if (ctx.Hard("vat_mismatch") && ctx.Spec.PrintedVatTotal is not null && showVat)
        {
            c.NoteHardCase("vat_mismatch");
        }
    }

    /// <summary>
    /// A VAT breakdown table between <paramref name="left"/> and <paramref name="right"/>:
    /// rate, net, VAT and gross of every VAT group, each cell labelled.
    /// </summary>
    public static void VatBreakdownTable(
        Composer c,
        RenderContext ctx,
        double left,
        double right,
        double size
    )
    {
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var width = Math.Max(right - left, 150);
        var x = right - width;
        var cols = new List<Column>
        {
            new(ctx.L("vat_rate"), width * 0.19, Align.Right),
            new(ctx.L("net"), width * 0.27, Align.Right),
            new(ctx.L("vat"), width * 0.27, Align.Right),
            new(ctx.L("gross"), width * 0.27, Align.Right),
        };
        var rows = t
            .VatGroups.Select(
                (g, i) =>
                    new[]
                    {
                        new Cell(fmt.Percent(g.Rate), Tag.Value(FieldPaths.Vat(i, "rate"))),
                        new Cell(fmt.Money(g.Net, false), Tag.Value(FieldPaths.Vat(i, "net"))),
                        new Cell(fmt.Money(g.Vat, false), Tag.Value(FieldPaths.Vat(i, "vat"))),
                        new Cell(fmt.Money(g.Gross, false), Tag.Value(FieldPaths.Vat(i, "gross"))),
                    }
            )
            .ToList();
        c.EnsureSpace((rows.Count + 1) * Composer.LineHeight(size) + 10);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = ctx.Font,
                Size = Math.Min(size, 8.5),
                Padding = 1.5,
                Grid = (ctx.Spec.Style.LogoSeed & 1) == 0,
                RuleColor = "#999999",
                HeaderBold = false,
            },
            x: x
        );
        c.Gap(4);
    }

    /// <summary>The printed VAT treatment note, if the treatment prints one.</summary>
    public static void VatNote(
        Composer c,
        RenderContext ctx,
        double size,
        double? x = null,
        double? width = null
    )
    {
        var text = Labels.VatTreatment(ctx.Txn.PrintedVatTreatment, ctx.Locale);
        if (ctx.Hard("vat_despite_exemption") && ctx.ShowsVat && text.Length > 0)
        {
            c.NoteHardCase("vat_despite_exemption");
        }

        if (text.Length == 0)
        {
            return;
        }

        c.Paragraph(
            [new Seg(text, Tag.Value(FieldPaths.VatTreatment))],
            ctx.Font,
            size,
            x,
            width,
            "#333333"
        );
    }

    /// <summary>Payment instructions with the issuer's IBAN and the payment reference.</summary>
    public static void PaymentNote(
        Composer c,
        RenderContext ctx,
        double size,
        double? x = null,
        double? width = null
    )
    {
        var issuer = ctx.Spec.Issuer;
        var t = ctx.Txn;
        var segs = new List<Seg>();
        if (ctx.Spec.Subtype is "credit_note")
        {
            segs.Add(
                new Seg(
                    ctx.English
                        ? "The amount will be transferred to your account."
                        : "Der Betrag wird Ihrem Konto gutgeschrieben."
                )
            );
        }
        else if (ctx.Spec.Subtype is Subtypes.CreditNoteIncoming)
        {
            segs.Add(
                new Seg(
                    ctx.English
                        ? "This credit note refers to invoice"
                        : "Diese Gutschrift bezieht sich auf die Rechnung"
                )
            );
            segs.Add(new Seg((ctx.Spec.Corrected?.Number ?? "") + "."));
            segs.Add(
                new Seg(
                    ctx.English
                        ? "We will refund the amount to your account."
                        : "Den Betrag erstatten wir auf Ihr Konto."
                )
            );
        }
        else if (ctx.Spec.Subtype is "cancellation")
        {
            segs.Add(
                new Seg(
                    ctx.English
                        ? "This document cancels invoice"
                        : "Hiermit stornieren wir die Rechnung"
                )
            );
            segs.Add(new Seg((ctx.Spec.Corrected?.Number ?? "") + "."));
        }
        else if (issuer.Account is { } acct && !ctx.Absent(FieldPaths.IssuerIban))
        {
            segs.Add(
                new Seg(
                    ctx.English
                        ? "Please transfer the amount to"
                        : "Bitte überweisen Sie den Betrag auf das Konto"
                )
            );
            segs.Add(new Seg(ctx.L("iban")));
            segs.Add(new Seg(ctx.Fmt.Iban(acct.Iban), Tag.Value(FieldPaths.IssuerIban)));
            segs.Add(new Seg($"({acct.BankName})."));
            if (t.Number is { } n && !ctx.Absent(FieldPaths.DocumentNumber))
            {
                segs.Add(
                    new Seg(
                        ctx.L("payment_reference") + ":",
                        Tag.Label(FieldPaths.PaymentReference)
                    )
                );
                segs.Add(new Seg(n, Tag.Value(FieldPaths.PaymentReference)));
            }
        }

        if (segs.Count > 0)
        {
            c.Paragraph(segs, ctx.Font, size, x, width, "#333333");
        }
    }

    /// <summary>Tax identifiers of the issuer as label/value rows.</summary>
    public static List<(string Label, string Value, string Field)> TaxIdRows(RenderContext ctx)
    {
        var rows = new List<(string, string, string)>();
        var issuer = ctx.Spec.Issuer;
        if (issuer.VatId is { } vat && !ctx.Absent(FieldPaths.IssuerVatId))
        {
            rows.Add((ctx.L("vat_id"), vat, FieldPaths.IssuerVatId));
        }

        if (issuer.TaxNumber is { } tn && !ctx.Absent(FieldPaths.IssuerTaxNumber))
        {
            rows.Add((ctx.L("tax_number"), tn, FieldPaths.IssuerTaxNumber));
        }

        return rows;
    }

    /// <summary>A footer with page numbers ("Seite 1 von 2").</summary>
    public static void PageNumbers(
        Composer c,
        RenderContext ctx,
        double size = 7,
        Align align = Align.Center
    )
    {
        if (c.PageCount <= 1 && ctx.Rng.Chance(0.5))
        {
            return;
        }

        var of = ctx.English ? "of" : "von";
        c.Footer(
            (p, n) => [new Seg($"{ctx.L("page")} {p} {of} {n}")],
            ctx.Font,
            size,
            align: align
        );
    }

    // ---- Bank statements --------------------------------------------------------------------

    /// <summary>The counterparty name printed on a statement line.</summary>
    public static string Counterparty(DocumentSpec spec, PaymentEvent p) =>
        spec.Parties.TryGetValue(p.CounterpartyId, out var party) ? party.Name : "";

    /// <summary>Statement lines as table rows with tagged cells.</summary>
    public static (List<Column> Columns, List<Cell[]> Rows) StatementTable(
        RenderContext ctx,
        double width,
        bool referenceColumn = true
    )
    {
        var fmt = ctx.Fmt;
        var cols = new List<Column> { new(ctx.L("booking_date"), 62) };
        var amountW = 78;
        var cpW = referenceColumn ? (width - 62 - amountW) * 0.42 : width - 62 - amountW;
        cols.Add(new Column(ctx.L("counterparty"), cpW, Align.Left, Wrap: true));
        if (referenceColumn)
        {
            cols.Add(
                new Column(ctx.L("reference"), width - 62 - amountW - cpW, Align.Left, Wrap: true)
            );
        }

        cols.Add(new Column(ctx.L("amount"), amountW, Align.Right));
        var rows = new List<Cell[]>();
        for (var i = 0; i < ctx.Spec.StatementPayments.Count; i++)
        {
            var p = ctx.Spec.StatementPayments[i];
            var cells = new List<Cell>
            {
                new(fmt.Date(p.Date!.Value), Tag.Value(FieldPaths.Statement(i, "booking_date"))),
                new(Counterparty(ctx.Spec, p), Tag.Value(FieldPaths.Statement(i, "counterparty"))),
            };
            if (referenceColumn)
            {
                cells.Add(new Cell(p.Reference, Tag.Value(FieldPaths.Statement(i, "reference"))));
            }

            cells.Add(
                new Cell(
                    fmt.Money(p.Amount, withCurrency: false),
                    Tag.Value(FieldPaths.Statement(i, "amount"))
                )
            );
            rows.Add([.. cells]);
        }

        return (cols, rows);
    }

    /// <summary>The closing balance of a statement.</summary>
    public static Money ClosingBalance(DocumentSpec spec) =>
        spec.OpeningBalance!.Value
        + Money.Sum(spec.StatementPayments.Select(p => p.Amount), spec.Currency);

    /// <summary>The running balance after a number of statement lines, as printed.</summary>
    public static Func<int, string> RunningBalance(RenderContext ctx) =>
        rows =>
            ctx.Fmt.Money(
                ctx.Spec.OpeningBalance!.Value
                    + Money.Sum(
                        ctx.Spec.StatementPayments.Take(rows).Select(p => p.Amount),
                        ctx.Spec.Currency
                    ),
                withCurrency: false
            );
}

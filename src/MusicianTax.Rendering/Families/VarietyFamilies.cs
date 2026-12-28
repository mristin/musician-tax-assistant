using MusicianTax.Schema;

namespace MusicianTax.Rendering.Families;

// Layout families of the variety worlds (generator 2.2, D36): only train documents use them.
// They add receipts that look like invoices but are paid on the spot, and bank statements
// whose reference sits in another place than a column of its own.

/// <summary>Wordings shared by the variety receipts.</summary>
internal static class VarietyWords
{
    /// <summary>How a paid receipt says it was paid.</summary>
    public static string PaidBy(RenderContext ctx)
    {
        var r = ctx.Rng;
        return ctx.English
            ? r.Pick([
                "Paid by card",
                "Paid in cash",
                "Paid by credit card",
                "Payment received",
                "Paid via PayPal",
            ])
            : r.Pick([
                "Bezahlt mit EC-Karte",
                "Bar bezahlt",
                "Bezahlt mit Kreditkarte",
                "Betrag erhalten",
                "Bezahlt per PayPal",
                "Zahlung per girocard erhalten",
            ]);
    }

    /// <summary>A title for a paid receipt of the document's subtype.</summary>
    public static string Title(RenderContext ctx, string kind)
    {
        var r = ctx.Rng;
        var subtype = ctx.Spec.Subtype;
        if (ctx.English)
        {
            return subtype switch
            {
                "hotel_folio" => r.Pick(["Accommodation receipt", "Stay receipt", "Room charges"]),
                "travel_ticket" => r.Pick(["Ticket", "E-ticket", "Travel receipt"]),
                "taxi_receipt" => r.Pick(["Taxi receipt", "Ride receipt", "Fare receipt"]),
                _ => kind == "online"
                    ? r.Pick(["Payment confirmation", "Order receipt", "Your receipt"])
                    : r.Pick(["Cash sale", "Paid invoice", "Sales receipt"]),
            };
        }

        return subtype switch
        {
            "hotel_folio" => r.Pick([
                "Übernachtungsbeleg",
                "Beherbergungsbeleg",
                "Rechnung Übernachtung (bezahlt)",
                "Aufenthaltsbeleg",
            ]),
            "travel_ticket" => r.Pick(["Fahrkarte", "Online-Ticket", "Fahrschein", "Reisebeleg"]),
            "taxi_receipt" => r.Pick(["Taxiquittung", "Fahrtbeleg", "Quittung Taxifahrt"]),
            _ => kind == "online"
                ? r.Pick(["Zahlungsbestätigung", "Bestellbeleg", "Ihr Kaufbeleg"])
                : r.Pick(["Barrechnung", "Rechnung (bezahlt)", "Kassenbeleg", "Verkaufsbeleg"]),
        };
    }
}

/// <summary>An A4 receipt that looks like an invoice but is paid on the spot.</summary>
public sealed class ReceiptA4Paid : ILayoutFamily
{
    public string Name => "receipt_a4_paid";

    public DocumentClass Class => DocumentClass.Receipt;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 54, 48, 54, 54);
        var size = r.Pick([9.0, 9.5, 10.0]);
        var top = c.Y;
        var logoLeft = r.Chance(0.5);
        Parts.IssuerBlock(
            c,
            ctx,
            logoLeft ? c.Left + 56 : c.Left,
            size - 0.5,
            nameBold: true,
            contact: r.Chance(0.6)
        );
        var leftBottom = c.Y;
        c.Logo(
            logoLeft ? c.Left : c.Right - 44,
            top,
            44,
            ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            ctx.Accent,
            Parts.Initials(ctx.Spec.Issuer.Name),
            f
        );
        c.Y = Math.Max(leftBottom, top + 50) + 20;
        var blockTop = c.Y;
        var title = VarietyWords.Title(ctx, "a4");
        var titleSize = size + 5;
        while (titleSize > size && c.Measure(title, f.Bold, titleSize) > c.Width - 230)
        {
            titleSize -= 0.5;
        }

        c.Line(title, f.Bold, titleSize, null, color: ctx.Accent);
        if (!ctx.Absent(FieldPaths.RecipientName))
        {
            c.Gap(4);
            Parts.RecipientLines(c, ctx, c.Left, size);
        }

        var lb = c.Y;
        c.Y = blockTop;
        c.KeyValues(
            [.. Parts.MetaRows(ctx, "receipt_number", includeDue: false), .. Parts.TaxIdRows(ctx)],
            f,
            size - 0.5,
            c.Right - 210,
            valueRight: c.Right
        );
        c.Y = Math.Max(lb, c.Y) + 16;
        var (cols, rows) = Parts.ItemsTable(
            ctx,
            c.Width,
            compact: r.Chance(0.5),
            withPosition: r.Chance(0.4),
            withVat: true
        );
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size - 0.5,
                HeaderFill = r.Chance(0.5) ? "#eeeeee" : null,
                RuleColor = r.Chance(0.5) ? "#bbbbbb" : null,
                ZebraFill = r.Chance(0.3) ? "#f7f7f7" : null,
            }
        );
        c.Gap(10);
        c.EnsureSpace(80);
        Parts.TotalsBlock(c, ctx, c.Right - 220, c.Right, size);
        c.Gap(10);
        var box = c.Y;
        c.Gap(5);
        c.Line(VarietyWords.PaidBy(ctx), f.Bold, size, null, c.Left + 8);
        c.Line(
            ctx.English
                ? r.Pick(["Balance due: 0.00", "Nothing left to pay.", "Thank you!"])
                : r.Pick([
                    "Offener Betrag: 0,00 €",
                    "Der Betrag wurde vollständig beglichen.",
                    "Vielen Dank für Ihren Besuch!",
                ]),
            f,
            size - 1,
            null,
            c.Left + 8,
            "#444444"
        );
        c.Gap(4);
        c.Rect(c.Left, box, c.Width, c.Y - box, null, ctx.Accent, 0.8);
        c.Gap(8);
        Parts.VatNote(c, ctx, size - 1);
        Parts.PageNumbers(c, ctx, 7);
        return c.Build();
    }
}

/// <summary>A ticket or booking voucher: coloured band, boxed fields, a bar code.</summary>
public sealed class ReceiptTicket : ILayoutFamily
{
    public string Name => "receipt_ticket";

    public DocumentClass Class => DocumentClass.Receipt;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var fmt = ctx.Fmt;
        var t = ctx.Txn;
        var lines = Math.Max(0, t.Lines.Count - 2);
        var page = new PageSize(595.276, 440 + (lines * 16));
        var c = new Composer(ctx.Fonts, page, 30, 26, 30, 26);
        var size = r.Pick([8.5, 9.0]);
        c.Rect(c.Left, c.Y, c.Width, 30, ctx.Accent);
        var ticketTitle = VarietyWords.Title(ctx, "ticket");
        var bandSize = 13.0;
        while (
            bandSize > 7
            && c.Measure(ctx.Spec.Issuer.Name, f.Bold, bandSize)
                + c.Measure(ticketTitle, f.Bold, bandSize - 1)
                + 40
                > c.Width
        )
        {
            bandSize -= 0.5;
        }

        c.Text(
            c.Left + 10,
            c.Y + 20,
            ctx.Spec.Issuer.Name,
            f.Bold,
            bandSize,
            Tag.Value(FieldPaths.IssuerName),
            "#ffffff"
        );
        c.Text(
            c.Right - 10,
            c.Y + 20,
            ticketTitle,
            f.Bold,
            bandSize - 1,
            null,
            "#ffffff",
            Align.Right
        );
        c.Y += 40;

        // Boxed fields: label above value.
        var meta = Parts.MetaRows(ctx, "receipt_number", includeDue: false);
        var boxW = c.Width / Math.Max(3, meta.Count);
        var x = c.Left;
        foreach (var (label, value, field) in meta.Take(4))
        {
            c.Rect(x, c.Y, boxW - 6, 30, "#f4f4f4", "#cccccc", 0.5);
            c.Text(
                x + 5,
                c.Y + 10,
                label == "–" ? (ctx.English ? "to" : "bis") : label,
                f,
                6.5,
                Tag.Label(field),
                "#666666"
            );
            c.Text(x + 5, c.Y + 24, value, f.Bold, size, Tag.Value(field));
            x += boxW;
        }

        c.Y += 42;
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            var bl = c.Y + c.Ascent(f, size);
            var qx = c.Left;
            if (l.Quantity != 1)
            {
                qx +=
                    c.Text(
                        qx,
                        bl,
                        fmt.Quantity(l.Quantity),
                        f,
                        size,
                        Tag.Value(FieldPaths.Line(i, "quantity"))
                    ) + c.Measure(" x ", f, size);
                c.Text(qx - c.Measure("x ", f, size), bl, "x", f, size);
            }

            var amountW = c.Text(
                c.Right,
                bl,
                fmt.Money(l.LineTotal, withCurrency: false),
                f,
                size,
                Tag.Value(FieldPaths.Line(i, "line_total")),
                align: Align.Right
            );
            var desc = c.Wrap(l.Description, f, size, c.Right - amountW - 12 - qx);
            foreach (var part in desc)
            {
                c.Text(
                    qx,
                    c.Y + c.Ascent(f, size),
                    part,
                    f,
                    size,
                    Tag.Value(FieldPaths.Line(i, "description"))
                );
                c.Y += Composer.LineHeight(size);
            }

            c.Rule(c.Y + 1, c.Left, c.Right, 0.3, "#dddddd");
            c.Gap(3);
        }

        c.Gap(6);
        var totalsTop = c.Y;
        Parts.TotalsBlock(c, ctx, c.Right - 230, c.Right, size + 0.5);
        var after = c.Y;

        // A bar code beside the totals.
        var bx = c.Left;
        var bars = r.Child("bars");
        for (var k = 0; k < 44; k++)
        {
            var w = bars.Pick([0.8, 1.2, 2.0]);
            c.Rect(bx, totalsTop + 2, w, 34, "#000000");
            bx += w + bars.Pick([0.8, 1.4]);
        }

        c.Y = Math.Max(after, totalsTop + 40) + 8;
        c.Line(VarietyWords.PaidBy(ctx), f, size, null, color: "#333333");
        if (ctx.Spec.Subtype == "travel_ticket")
        {
            c.Line(
                ctx.English
                    ? "Valid only with photo ID. Non-transferable."
                    : "Gültig nur mit Lichtbildausweis. Nicht übertragbar.",
                f,
                size - 1.5,
                null,
                color: "#666666"
            );
        }

        var ids = Parts.TaxIdRows(ctx);
        if (ids.Count > 0)
        {
            c.KeyValues(ids, f, size - 1.5, c.Left, valueX: c.Left + 90, labelColor: "#666666");
        }

        Parts.VatNote(c, ctx, size - 1.5);
        return c.Build();
    }
}

/// <summary>A printed e-mail or web page: payment confirmation of an online purchase.</summary>
public sealed class ReceiptOnline : ILayoutFamily
{
    public string Name => "receipt_online";

    public DocumentClass Class => DocumentClass.Receipt;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var fmt = ctx.Fmt;
        var t = ctx.Txn;
        var issuer = ctx.Spec.Issuer;
        var c = new Composer(ctx.Fonts, PageSize.A4, 46, 30, 46, 40);
        var size = r.Pick([9.0, 9.5]);
        var mail = r.Chance(0.6);
        if (mail)
        {
            // Print header of a mail client.
            c.Line(
                $"{fmt.Date(ctx.Spec.DocumentDate)} {r.Between(7, 22):00}:{r.Between(0, 59):00}",
                f,
                7,
                null,
                color: "#777777"
            );
            c.Gap(4);
            var from = issuer.Email ?? ("noreply@" + issuer.Name.Replace(' ', '-') + ".example");
            var headers = new[]
            {
                (ctx.English ? "From:" : "Von:", from),
                (
                    ctx.English ? "Subject:" : "Betreff:",
                    VarietyWords.Title(ctx, "online") + " " + (ctx.Spec.DocumentNumber ?? "")
                ),
            };
            foreach (var (label, value) in headers)
            {
                var hb = c.Y + c.Ascent(f, size - 1);
                c.Text(c.Left, hb, label, f.Bold, size - 1);
                c.Text(c.Left + 60, hb, value, f, size - 1);
                c.Y += Composer.LineHeight(size - 1);
            }

            c.Rule(c.Y + 2, c.Left, c.Right, 0.6, "#999999");
            c.Gap(12);
        }

        c.Line(issuer.Name, f.Bold, size + 6, Tag.Value(FieldPaths.IssuerName), color: ctx.Accent);
        c.Gap(6);
        c.Line(VarietyWords.Title(ctx, "online"), f, size + 3);
        c.Paragraph(
            [
                new(
                    ctx.English
                        ? "Thank you for your purchase. We have received your payment."
                        : "Vielen Dank für Ihren Einkauf. Ihre Zahlung ist bei uns eingegangen."
                ),
            ],
            f,
            size,
            color: "#333333"
        );
        c.Gap(8);
        c.KeyValues(
            Parts.MetaRows(ctx, "receipt_number", includeDue: false),
            f,
            size - 0.5,
            c.Left,
            valueX: c.Left + 130,
            boldLabels: true
        );
        if (!ctx.Absent(FieldPaths.RecipientName))
        {
            c.Gap(6);
            Parts.RecipientLines(c, ctx, c.Left, size - 0.5);
        }

        c.Gap(12);
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            c.EnsureSpace(Composer.LineHeight(size) * 2);
            var bl = c.Y + c.Ascent(f, size);
            var amountW = c.Text(
                c.Right,
                bl,
                fmt.Money(l.LineTotal),
                f,
                size,
                Tag.Value(FieldPaths.Line(i, "line_total")),
                align: Align.Right
            );
            foreach (var part in c.Wrap(l.Description, f.Bold, size, c.Width - amountW - 16))
            {
                c.Text(
                    c.Left,
                    c.Y + c.Ascent(f.Bold, size),
                    part,
                    f.Bold,
                    size,
                    Tag.Value(FieldPaths.Line(i, "description"))
                );
                c.Y += Composer.LineHeight(size);
            }

            var qb = c.Y + c.Ascent(f, size - 1);
            var qx = c.Left;
            qx +=
                c.Text(qx, qb, ctx.English ? "Quantity:" : "Menge:", f, size - 1, null, "#666666")
                + c.Measure(" ", f, size - 1);
            qx +=
                c.Text(
                    qx,
                    qb,
                    fmt.Quantity(l.Quantity),
                    f,
                    size - 1,
                    Tag.Value(FieldPaths.Line(i, "quantity")),
                    "#666666"
                ) + c.Measure("  ", f, size - 1);
            qx +=
                c.Text(qx, qb, ctx.English ? "à" : "à", f, size - 1, null, "#666666")
                + c.Measure(" ", f, size - 1);
            c.Text(
                qx,
                qb,
                fmt.UnitPrice(l.UnitPrice, t.Currency),
                f,
                size - 1,
                Tag.Value(FieldPaths.Line(i, "unit_price")),
                "#666666"
            );
            c.Y += Composer.LineHeight(size);
            c.Rule(c.Y, c.Left, c.Right, 0.3, "#dddddd");
            c.Gap(4);
        }

        c.Gap(6);
        c.EnsureSpace(70);
        Parts.TotalsBlock(c, ctx, c.Right - 230, c.Right, size);
        c.Gap(10);
        c.Line(VarietyWords.PaidBy(ctx), f.Bold, size);
        c.Gap(14);
        var footer = string.Join(
            " · ",
            new[]
            {
                issuer.Name,
                Parts.AddressLine1(issuer.Address),
                Parts.AddressLine2(issuer.Address),
                issuer.Website,
            }.Where(s => !string.IsNullOrEmpty(s))
        );
        c.Paragraph([new(footer)], f, size - 2, color: "#777777");
        var ids = Parts.TaxIdRows(ctx);
        if (ids.Count > 0)
        {
            c.KeyValues(ids, f, size - 2, c.Left, valueX: c.Left + 90, labelColor: "#777777");
        }

        Parts.VatNote(c, ctx, size - 2);
        if (!mail)
        {
            Parts.PageNumbers(c, ctx, 7);
        }

        return c.Build();
    }
}

/// <summary>A statement whose bookings are blocks: date, name and amount, the reference below.</summary>
public sealed class StatementBlocks : ILayoutFamily
{
    public string Name => "statement_blocks";

    public DocumentClass Class => DocumentClass.BankStatement;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var fmt = ctx.Fmt;
        var spec = ctx.Spec;
        var c = new Composer(ctx.Fonts, PageSize.A4, 48, 38, 48, 48);
        var size = r.Pick([8.0, 8.5, 9.0]);
        c.Line(spec.Issuer.Name, f.Bold, 13, Tag.Value(FieldPaths.IssuerName), color: ctx.Accent);
        c.Line(
            ctx.English
                ? r.Pick(["Account activity", "Statement of account", "Transactions"])
                : r.Pick(["Umsatzanzeige", "Kontoumsätze", "Kontoauszug", "Finanzstatus"]),
            f,
            10
        );
        c.Gap(8);
        var top = c.Y;
        if (r.Chance(0.6))
        {
            Parts.RecipientLines(c, ctx, c.Left, size);
        }

        var lb = c.Y;
        c.Y = top;
        c.KeyValues(
            StatementParts.HeaderRows(ctx),
            f,
            size,
            c.Left + (c.Width / 2),
            valueX: c.Left + (c.Width / 2) + 95
        );
        c.Y = Math.Max(lb, c.Y) + 10;
        StatementParts.Balance(
            c,
            ctx,
            "opening_balance",
            spec.OpeningBalance!.Value,
            FieldPaths.OpeningBalance,
            size,
            c.Left,
            c.Right,
            false
        );
        c.Rule(c.Y + 1, c.Left, c.Right, 0.8, ctx.Accent);
        c.Gap(6);
        var dateW = spec
            .StatementPayments.Select(p => c.Measure(fmt.Date(p.Date!.Value), f, size))
            .DefaultIfEmpty(0)
            .Max();
        var nameX = c.Left + Math.Max(70, dateW + 10);
        var refAbove = r.Chance(0.3);
        for (var i = 0; i < spec.StatementPayments.Count; i++)
        {
            var p = spec.StatementPayments[i];
            var lh = Composer.LineHeight(size);
            c.EnsureSpace(lh * 3 + 4);
            var bl = c.Y + c.Ascent(f, size);
            c.Text(
                c.Left,
                bl,
                fmt.Date(p.Date!.Value),
                f,
                size,
                Tag.Value(FieldPaths.Statement(i, "booking_date"))
            );
            var amountW = c.Text(
                c.Right,
                bl,
                fmt.Money(p.Amount, withCurrency: false),
                f.Bold,
                size,
                Tag.Value(FieldPaths.Statement(i, "amount")),
                align: Align.Right
            );
            var width = c.Right - amountW - 10 - nameX;
            var name = Parts.Counterparty(spec, p);
            var nameLines = c.Wrap(name, f.Bold, size, width);
            List<string> refLines = string.IsNullOrEmpty(p.Reference)
                ? []
                : c.Wrap(p.Reference, f, size - 0.5, width);
            void Name()
            {
                foreach (var part in nameLines)
                {
                    c.Text(
                        nameX,
                        c.Y + c.Ascent(f.Bold, size),
                        part,
                        f.Bold,
                        size,
                        Tag.Value(FieldPaths.Statement(i, "counterparty"))
                    );
                    c.Y += lh;
                }
            }

            void Reference()
            {
                foreach (var part in refLines)
                {
                    c.Text(
                        nameX,
                        c.Y + c.Ascent(f, size - 0.5),
                        part,
                        f,
                        size - 0.5,
                        Tag.Value(FieldPaths.Statement(i, "reference")),
                        "#555555"
                    );
                    c.Y += Composer.LineHeight(size - 0.5);
                }
            }

            if (refAbove)
            {
                Reference();
                Name();
            }
            else
            {
                Name();
                Reference();
            }

            c.Rule(c.Y + 1, c.Left, c.Right, 0.3, "#cccccc");
            c.Gap(4);
        }

        c.Gap(4);
        StatementParts.Balance(
            c,
            ctx,
            "closing_balance",
            Parts.ClosingBalance(spec),
            FieldPaths.ClosingBalance,
            size + 0.5,
            c.Left,
            c.Right,
            true
        );
        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }
}

/// <summary>An online-banking export: value date, name and purpose, amount and running balance.</summary>
public sealed class StatementExport : ILayoutFamily
{
    public string Name => "statement_export";

    public DocumentClass Class => DocumentClass.BankStatement;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var fmt = ctx.Fmt;
        var spec = ctx.Spec;
        var landscape = r.Chance(0.5);
        var c = new Composer(
            ctx.Fonts,
            landscape ? PageSize.A4Landscape : PageSize.A4,
            36,
            30,
            36,
            40
        );
        var size = r.Pick([7.5, 8.0]);
        c.Line(
            ctx.English ? "Online banking – transactions" : "Online-Banking – Umsätze",
            f,
            7,
            null,
            color: "#777777"
        );
        c.Line(spec.Issuer.Name, f.Bold, 12, Tag.Value(FieldPaths.IssuerName));
        c.Gap(4);
        c.KeyValues(StatementParts.HeaderRows(ctx), f, size, c.Left, valueX: c.Left + 100);
        c.Gap(8);
        var dateW = 54.0;
        var amountW = 70.0;
        var balanceW = r.Chance(0.6) ? 70.0 : 0;
        var rest = c.Width - (2 * dateW) - amountW - balanceW;
        // Wide enough for the longest word of a name: cells wrap at spaces only.
        var longest = spec
            .StatementPayments.SelectMany(p => Parts.Counterparty(spec, p).Split(' '))
            .Select(w => c.Measure(w, f, size))
            .DefaultIfEmpty(0)
            .Max();
        var cpW = Math.Min(rest * 0.6, Math.Max(rest * 0.38, longest + 8));
        var cols = new List<Column>
        {
            new(ctx.L("booking_date"), dateW),
            new(ctx.English ? "Value date" : "Wertstellung", dateW),
            new(ctx.L("counterparty"), cpW, Align.Left, Wrap: true),
            new(ctx.L("reference"), rest - cpW, Align.Left, Wrap: true),
            new(ctx.L("amount"), amountW, Align.Right),
        };
        if (balanceW > 0)
        {
            cols.Add(new Column(ctx.English ? "Balance" : "Saldo", balanceW, Align.Right));
        }

        var rows = new List<Cell[]>();
        var running = spec.OpeningBalance!.Value;
        for (var i = 0; i < spec.StatementPayments.Count; i++)
        {
            var p = spec.StatementPayments[i];
            running += p.Amount;
            var date = fmt.Date(p.Date!.Value);
            var cells = new List<Cell>
            {
                new(date, Tag.Value(FieldPaths.Statement(i, "booking_date"))),
                new(date),
                new(
                    Parts.Counterparty(spec, p),
                    Tag.Value(FieldPaths.Statement(i, "counterparty"))
                ),
                new(p.Reference, Tag.Value(FieldPaths.Statement(i, "reference"))),
                new(
                    fmt.Money(p.Amount, withCurrency: false),
                    Tag.Value(FieldPaths.Statement(i, "amount"))
                ),
            };
            if (balanceW > 0)
            {
                cells.Add(new Cell(fmt.Money(running, withCurrency: false)));
            }

            rows.Add([.. cells]);
        }

        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                ZebraFill = r.Chance(0.5) ? "#f3f3f3" : null,
                RuleColor = r.Chance(0.5) ? "#dddddd" : null,
                HeaderFill = "#e4e4e4",
                Padding = 2,
            }
        );
        c.Gap(8);
        StatementParts.Balance(
            c,
            ctx,
            "opening_balance",
            spec.OpeningBalance!.Value,
            FieldPaths.OpeningBalance,
            size,
            c.Left,
            c.Left + 260,
            false
        );
        StatementParts.Balance(
            c,
            ctx,
            "closing_balance",
            Parts.ClosingBalance(spec),
            FieldPaths.ClosingBalance,
            size,
            c.Left,
            c.Left + 260,
            true
        );
        Parts.PageNumbers(c, ctx, 6.5, Align.Right);
        return c.Build();
    }
}

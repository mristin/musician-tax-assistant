using MusicianTax.Schema;

namespace MusicianTax.Rendering.Families;

/// <summary>An 80 mm thermal till receipt in a monospace font, with variable length.</summary>
public sealed class ReceiptThermal : ILayoutFamily
{
    public string Name => "receipt_thermal";

    public DocumentClass Class => DocumentClass.Receipt;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var f = new FontRef(r.Pick(Synthesis.FontFamilies.Monospace));
        var size = r.Pick([7.0, 7.5]);
        var c = new Composer(ctx.Fonts, PageSize.Thermal(3000), 14, 18, 14, 18);
        var issuer = ctx.Spec.Issuer;
        c.Line(
            issuer.Name,
            f.Bold,
            size + 1.5,
            Tag.Value(FieldPaths.IssuerName),
            align: Align.Center
        );
        c.Line(Parts.AddressLine1(issuer.Address), f, size, null, align: Align.Center);
        c.Line(Parts.AddressLine2(issuer.Address), f, size, null, align: Align.Center);
        if (issuer.Phone is { } phone)
        {
            c.Line("Tel. " + phone, f, size, null, align: Align.Center);
        }

        foreach (var (label, value, field) in Parts.TaxIdRows(ctx))
        {
            var lh = Composer.LineHeight(size);
            var baseline = c.Y + c.Ascent(f, size);
            var w = c.Measure(label + " " + value, f, size);
            var x = c.Left + ((c.Width - w) / 2);
            x += c.Text(x, baseline, label, f, size, Tag.Label(field)) + c.Measure(" ", f, size);
            c.Text(x, baseline, value, f, size, Tag.Value(field));
            c.Y += lh;
        }

        Dashes(c, f, size);
        c.Line(
            ctx.L("receipt_title").ToUpperInvariant(),
            f.Bold,
            size + 1,
            null,
            align: Align.Center
        );
        c.Gap(2);
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            var lh = Composer.LineHeight(size);
            var baseline = c.Y + c.Ascent(f, size);
            var rate =
                t.VatGroups.Count > 1 ? (l.VatRate == t.VatGroups[0].Rate ? " A" : " B") : "";
            var amountW = c.Text(
                c.Right,
                baseline,
                fmt.Money(l.LineTotal, false),
                f,
                size,
                Tag.Value(FieldPaths.Line(i, "line_total")),
                align: Align.Right
            );
            if (rate.Length > 0)
            {
                c.Text(c.Right + 1, baseline, rate.Trim(), f, size - 1, null);
            }

            foreach (
                var (line, k) in c.Wrap(l.Description, f, size, c.Width - amountW - 8)
                    .Select((s, k) => (s, k))
            )
            {
                c.Text(
                    c.Left,
                    c.Y + c.Ascent(f, size),
                    line,
                    f,
                    size,
                    Tag.Value(FieldPaths.Line(i, "description"))
                );
                c.Y += lh;
                _ = k;
            }

            if (l.Quantity != 1)
            {
                var qx = c.Left + 10;
                var bl = c.Y + c.Ascent(f, size);
                qx +=
                    c.Text(
                        qx,
                        bl,
                        fmt.Quantity(l.Quantity),
                        f,
                        size,
                        Tag.Value(FieldPaths.Line(i, "quantity"))
                    ) + c.Measure(" ", f, size);
                qx += c.Text(qx, bl, "x", f, size) + c.Measure(" ", f, size);
                c.Text(
                    qx,
                    bl,
                    fmt.UnitPrice(l.UnitPrice, t.Currency),
                    f,
                    size,
                    Tag.Value(FieldPaths.Line(i, "unit_price"))
                );
                c.Y += lh;
            }
        }

        Dashes(c, f, size);
        Parts.TotalsBlock(c, ctx, c.Left, c.Right, size + 0.5);
        Dashes(c, f, size);
        var paid = r.Chance(0.5)
            ? (ctx.English ? "Card payment" : "Kartenzahlung")
            : (ctx.English ? "Cash" : "Bar");
        c.Line(paid, f, size);
        var datetime = fmt.Date(ctx.Spec.DocumentDate);
        var bl2 = c.Y + c.Ascent(f, size);
        var dx = c.Left;
        dx +=
            c.Text(dx, bl2, datetime, f, size, Tag.Value(FieldPaths.DocumentDate))
            + c.Measure(" ", f, size);
        c.Text(dx, bl2, $"{r.Between(8, 20):00}:{r.Between(0, 59):00}", f, size);
        if (ctx.Spec.DocumentNumber is { } n && !ctx.Absent(FieldPaths.DocumentNumber))
        {
            c.Text(
                c.Right,
                bl2,
                n,
                f,
                size,
                Tag.Value(FieldPaths.DocumentNumber),
                align: Align.Right
            );
        }

        c.Y += Composer.LineHeight(size);
        c.Gap(4);
        c.Line(
            ctx.English
                ? "Thank you for your visit!"
                : r.Pick([
                    "Vielen Dank für Ihren Einkauf!",
                    "Danke und bis bald!",
                    "Umtausch nur mit Beleg.",
                ]),
            f,
            size,
            null,
            align: Align.Center
        );
        Parts.VatNote(c, ctx, size - 0.5);
        return c.BuildTrimmed();
    }

    private static void Dashes(Composer c, FontRef f, double size)
    {
        var dash = new string('-', Math.Max(8, (int)(c.Width / c.Measure("-", f, size))));
        c.Line(dash, f, size, null, color: "#444444");
    }
}

/// <summary>A hotel folio on A4: nights, extras, VAT summary.</summary>
public sealed class ReceiptFolio : ILayoutFamily
{
    public string Name => "receipt_folio";

    public DocumentClass Class => DocumentClass.Receipt;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var t = ctx.Txn;
        var c = new Composer(ctx.Fonts, PageSize.A4, 56, 44, 56, 56);
        var size = r.Pick([9.0, 9.5]);
        c.Logo(
            (c.Left + c.Right) / 2 - 20,
            c.Y,
            40,
            ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            ctx.Accent,
            Parts.Initials(ctx.Spec.Issuer.Name),
            f
        );
        c.Y += ctx.Spec.Style.LogoKind == "none" ? 0 : 48;
        c.Line(
            ctx.Spec.Issuer.Name,
            f.Bold,
            15,
            Tag.Value(FieldPaths.IssuerName),
            color: ctx.Accent,
            align: Align.Center
        );
        var issuer = ctx.Spec.Issuer;
        c.Line(
            $"{Parts.AddressLine1(issuer.Address)} · {Parts.AddressLine2(issuer.Address)}",
            f,
            size - 1,
            null,
            color: "#555555",
            align: Align.Center
        );
        c.Gap(18);
        var top = c.Y;
        c.Line(
            ctx.Spec.Class == DocumentClass.Receipt && ctx.Spec.Subtype == "hotel_folio"
                ? ctx.L("folio_title")
                : ctx.L("receipt_title"),
            f.Bold,
            14
        );
        if (!ctx.Absent(FieldPaths.RecipientName))
        {
            Parts.RecipientLines(c, ctx, c.Left, size);
        }
        else
        {
            c.Line(ctx.English ? "Guest" : "Gast", f, size, null, color: "#555555");
        }

        var leftBottom = c.Y;
        c.Y = top;
        c.KeyValues(
            [.. Parts.MetaRows(ctx, "receipt_number", includeDue: false), .. Parts.TaxIdRows(ctx)],
            f,
            size - 0.5,
            c.Right - 200,
            valueRight: c.Right
        );
        c.Y = Math.Max(leftBottom, c.Y) + 18;
        var (cols, rows) = Parts.ItemsTable(
            ctx,
            c.Width,
            compact: false,
            withPosition: false,
            withVat: true
        );
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size - 0.5,
                HeaderFill = "#f0f0f0",
                RuleColor = "#cccccc",
            }
        );
        c.Gap(10);
        c.EnsureSpace(60);
        Parts.TotalsBlock(c, ctx, c.Right - 220, c.Right, size);
        c.Gap(12);
        c.Line(
            r.Pick([
                "Bezahlt mit Kreditkarte. Vielen Dank für Ihren Aufenthalt!",
                "Betrag dankend erhalten.",
                "Wir freuen uns auf Ihren nächsten Besuch.",
            ]),
            f,
            size - 1,
            null,
            color: "#555555"
        );
        Parts.VatNote(c, ctx, size - 1);
        Parts.PageNumbers(c, ctx);
        _ = t;
        return c.Build();
    }
}

/// <summary>A small "Quittung" form (A6 landscape-like) with a single amount and purpose.</summary>
public sealed class ReceiptQuittung : ILayoutFamily
{
    public string Name => "receipt_quittung";

    public DocumentClass Class => DocumentClass.Receipt;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var lines = Math.Max(0, t.Lines.Count - 2);
        var c = new Composer(ctx.Fonts, new PageSize(419.528, 300 + (lines * 14)), 26, 22, 26, 22);
        var size = 9.0;
        c.Rect(
            c.Left - 6,
            c.Top - 4,
            c.Width + 12,
            c.Size.Height - c.Top - c.MarginBottom + 8,
            null,
            ctx.Accent,
            1.2
        );
        c.Line(ctx.L("receipt_title").ToUpperInvariant(), f.Bold, 16, null, color: ctx.Accent);
        if (ctx.Spec.DocumentNumber is { } n && !ctx.Absent(FieldPaths.DocumentNumber))
        {
            c.Text(
                c.Right,
                c.Top + c.Ascent(f, size),
                n,
                f,
                size,
                Tag.Value(FieldPaths.DocumentNumber),
                align: Align.Right
            );
            c.Text(
                c.Right - c.Measure(n, f, size) - 4,
                c.Top + c.Ascent(f, size),
                ctx.L("receipt_number"),
                f,
                size,
                Tag.Label(FieldPaths.DocumentNumber),
                align: Align.Right
            );
        }

        c.Gap(6);
        var lh = Composer.LineHeight(size + 3);
        c.Text(
            c.Left,
            c.Y + c.Ascent(f, size),
            ctx.English ? "Amount" : "Betrag",
            f,
            size,
            Tag.Label(FieldPaths.GrossTotal)
        );
        c.Text(
            c.Left + 110,
            c.Y + c.Ascent(f.Bold, size + 3),
            fmt.Money(t.GrossTotal),
            f.Bold,
            size + 3,
            Tag.Value(FieldPaths.GrossTotal)
        );
        c.Y += lh;
        c.Rule(c.Y, c.Left + 110, c.Right, 0.4, "#888888");
        c.Gap(6);
        if (ctx.VatTable)
        {
            Parts.VatBreakdownTable(c, ctx, c.Left, c.Right, size);
        }
        else if (ctx.ShowsVat)
        {
            for (var i = 0; i < t.VatGroups.Count; i++)
            {
                var g = t.VatGroups[i];
                var vat = ctx.Spec.PrintedVatTotal ?? g.Vat;
                var path =
                    t.VatGroups.Count == 1 || ctx.Spec.PrintedVatTotal is not null
                        ? FieldPaths.VatTotal
                        : FieldPaths.Vat(i, "vat");
                var bl = c.Y + c.Ascent(f, size);
                c.Text(
                    c.Left,
                    bl,
                    $"{ctx.L("vat_contained")} {fmt.Percent(g.Rate)}",
                    f,
                    size,
                    Tag.Label(path.Split('#')[0])
                );
                c.Text(c.Left + 110, bl, fmt.Money(vat), f, size, Tag.Value(path));
                c.Y += Composer.LineHeight(size);
                if (ctx.Spec.PrintedVatTotal is not null)
                {
                    c.NoteHardCase("vat_mismatch");
                    break;
                }
            }
        }

        c.Gap(4);
        c.Text(c.Left, c.Y + c.Ascent(f, size), ctx.English ? "For" : "für", f, size, null);
        var saveY = c.Y;
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            var bl = c.Y + c.Ascent(f, size);
            var x = c.Left + 110;
            x +=
                c.Text(x, bl, l.Description, f, size, Tag.Value(FieldPaths.Line(i, "description")))
                + c.Measure(" ", f, size);
            c.Text(
                c.Right,
                bl,
                fmt.Money(l.LineTotal, false),
                f,
                size,
                Tag.Value(FieldPaths.Line(i, "line_total")),
                align: Align.Right
            );
            c.Y += Composer.LineHeight(size);
            _ = x;
        }

        c.Y = Math.Max(c.Y, saveY + Composer.LineHeight(size));
        c.Gap(4);
        if (ctx.Absent(FieldPaths.RecipientName))
        {
            c.Paragraph(
                [new(ctx.English ? "received with thanks." : "Betrag dankend erhalten.")],
                f,
                size
            );
        }
        else
        {
            c.Paragraph(
                [
                    new(ctx.English ? "received with thanks from" : "dankend erhalten von"),
                    new(ctx.Spec.Recipient.Name, Tag.Value(FieldPaths.RecipientName)),
                ],
                f,
                size
            );
        }
        c.Gap(10);
        var bl3 = c.Y + c.Ascent(f, size);
        var xx = c.Left;
        xx +=
            c.Text(
                xx,
                bl3,
                Parts.AddressLine2(ctx.Spec.Issuer.Address).Split(' ', 2)[^1] + ",",
                f,
                size
            ) + c.Measure(" ", f, size);
        xx += c.Text(
            xx,
            bl3,
            fmt.Date(ctx.Spec.DocumentDate),
            f,
            size,
            Tag.Value(FieldPaths.DocumentDate)
        );
        // A long name that would run into the date is signed on the next line.
        var signFont = new FontRef("dejavu_serif", FontStyle.Italic);
        if (c.Right - c.Measure(ctx.Spec.Issuer.Name, signFont, size + 1) < xx + 12)
        {
            c.Y += Composer.LineHeight(size);
            bl3 = c.Y + c.Ascent(signFont, size + 1);
        }

        c.Text(
            c.Right,
            bl3,
            ctx.Spec.Issuer.Name,
            signFont,
            size + 1,
            Tag.Value(FieldPaths.IssuerName),
            "#1a3fa6",
            Align.Right
        );
        c.Y += Composer.LineHeight(size + 1);
        c.Rule(c.Y, c.Right - 160, c.Right, 0.4, "#888888");
        c.Text(
            c.Right,
            c.Y + 8,
            ctx.English ? "Signature" : "Unterschrift / Stempel",
            f,
            6,
            null,
            "#777777",
            Align.Right
        );
        c.Y += 12;
        c.Gap(4);
        Parts.VatNote(c, ctx, size - 1.5);
        return c.Build();
    }
}

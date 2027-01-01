using MusicianTax.Schema;

namespace MusicianTax.Rendering.Families;

/// <summary>DIN 5008-like business letter: address window, info block, table, footer columns.</summary>
public sealed class InvoiceDin5008 : ILayoutFamily
{
    public string Name => "invoice_din5008";

    public DocumentClass Class => DocumentClass.Invoice;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var c = new Composer(ctx.Fonts, PageSize.A4, 70, 40, 56, 70);
        var f = ctx.Font;
        var size = r.Pick([9.0, 9.5, 10.0]);
        c.FooterReserve = 0;
        c.Logo(
            c.Right - 60,
            40,
            52,
            ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            ctx.Accent,
            Parts.Initials(ctx.Spec.Issuer.Name),
            f
        );
        c.Y = 44;
        c.Line(
            ctx.Spec.Issuer.Name,
            f.Bold,
            14,
            Tag.Value(FieldPaths.IssuerName),
            color: ctx.Accent
        );
        Parts.AddressWindow(c, ctx, c.Left, 128, size);
        // Info block on the right, level with the address window.
        var saved = c.Y;
        c.Y = 128;
        c.KeyValues(Parts.MetaRows(ctx), f, size - 0.5, c.Right - 175, valueRight: c.Right);
        c.Y = Math.Max(saved, c.Y) + 28;
        c.Line(Parts.InvoiceTitle(ctx), f.Bold, 15);
        c.Gap(4);
        c.Paragraph(
            [
                new(
                    ctx.English
                        ? "We charge you for the following services:"
                        : r.Pick([
                            "Für unsere Leistungen berechnen wir Ihnen:",
                            "Wir erlauben uns, Ihnen folgende Leistungen in Rechnung zu stellen:",
                            "Vielen Dank für Ihren Auftrag. Wir berechnen:",
                        ])
                ),
            ],
            f,
            size
        );
        c.Gap(6);
        var (cols, rows) = Parts.ItemsTable(ctx, c.Width, compact: false);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size - 0.5,
                HeaderFill = "#eeeeee",
            },
            carry: new CarryOver(ctx.L("carry_over"), cols.Count - 1, Parts.RunningLineSum(ctx))
        );
        c.Gap(8);
        c.EnsureSpace(60);
        Parts.TotalsBlock(c, ctx, c.Right - 210, c.Right, size);
        c.Gap(10);
        Parts.VatNote(c, ctx, size - 0.5);
        Parts.PaymentNote(c, ctx, size - 0.5);
        c.Gap(6);
        c.Line(
            ctx.English
                ? "Kind regards"
                : r.Pick([
                    "Mit freundlichen Grüßen",
                    "Freundliche Grüße",
                    "Vielen Dank für Ihr Vertrauen.",
                ]),
            f,
            size
        );
        // Footer columns on the last page: tax IDs.
        var ids = Parts.TaxIdRows(ctx);
        if (ids.Count > 0)
        {
            c.Y = Math.Max(c.Y + 8, c.Bottom - (ids.Count * Composer.LineHeight(7)) - 4);
            if (c.Y + (ids.Count * Composer.LineHeight(7)) > c.Bottom)
            {
                c.NewPage();
            }

            c.Rule(c.Y - 3, c.Left, c.Right, 0.4, "#999999");
            c.KeyValues(ids, f, 7, c.Left, valueX: c.Left + 70);
        }

        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }
}

/// <summary>Modern invoice with a coloured sidebar that carries the issuer's details.</summary>
public sealed class InvoiceSidebar : ILayoutFamily
{
    public string Name => "invoice_sidebar";

    public DocumentClass Class => DocumentClass.Invoice;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        const double barW = 150;
        void Bar(Composer k) => k.Rect(0, 0, barW, k.Size.Height, ctx.Accent);
        var c = new Composer(ctx.Fonts, PageSize.A4, barW + 28, 48, 40, 48, Bar);
        Bar(c);
        var size = r.Pick([9.0, 9.5]);
        // Sidebar content (white on accent).
        var saved = c.Y;
        c.Logo(
            18,
            40,
            40,
            ctx.Spec.Style.LogoKind == "none" ? "circle_initials" : ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            "#ffffff",
            Parts.Initials(ctx.Spec.Issuer.Name),
            f,
            ctx.Accent
        );
        c.Y = 96;
        foreach (var line in c.Wrap(ctx.Spec.Issuer.Name, f.Bold, 10, barW - 30))
        {
            c.Line(line, f.Bold, 10, Tag.Value(FieldPaths.IssuerName), 16, "#ffffff");
        }

        c.Gap(4);
        var issuer = ctx.Spec.Issuer;
        c.Line(Parts.AddressLine1(issuer.Address), f, 7.5, null, 16, "#ffffff");
        c.Line(Parts.AddressLine2(issuer.Address), f, 7.5, null, 16, "#ffffff");
        if (issuer.Phone is { } phone)
        {
            c.Line(phone, f, 7.5, null, 16, "#ffffff");
        }

        if (issuer.Email is { } email && c.Measure(email, f, 7.5) < barW - 24)
        {
            c.Line(email, f, 7.5, null, 16, "#ffffff");
        }

        c.Gap(10);
        foreach (var (label, value, field) in Parts.TaxIdRows(ctx))
        {
            c.Line(label, f, 6.5, Tag.Label(field), 16, "#ffffff");
            c.Line(value, f, 7.5, Tag.Value(field), 16, "#ffffff");
        }

        if (
            issuer.Account is { } acct
            && !ctx.Absent(FieldPaths.IssuerIban)
            && ctx.Spec.Subtype
                is not ("credit_note" or "cancellation" or Subtypes.CreditNoteIncoming)
        )
        {
            c.Gap(6);
            c.Line(ctx.L("iban"), f, 6.5, Tag.Label(FieldPaths.IssuerIban), 16, "#ffffff");
            foreach (var part in SplitIban(ctx.Fmt.Iban(acct.Iban)))
            {
                c.Line(part, f, 7.5, Tag.Value(FieldPaths.IssuerIban), 16, "#ffffff");
            }
        }

        // Main column.
        c.Y = saved;
        c.Line(Parts.InvoiceTitle(ctx).ToUpperInvariant(), f.Bold, 20, null, color: ctx.Accent);
        c.Gap(10);
        var top = c.Y;
        c.Line(ctx.L("customer"), f.Bold, 8, null, color: "#666666");
        Parts.RecipientLines(c, ctx, c.Left, size);
        var afterRecipient = c.Y;
        // A recipient name that would run into the meta rows pushes them below it.
        var recipient = ctx.Spec.Recipient;
        var widest = new[]
        {
            ctx.Absent(FieldPaths.RecipientName) ? "" : recipient.Name,
            Parts.AddressLine1(recipient.Address),
            Parts.AddressLine2(recipient.Address),
        }
            .Select(t => c.Measure(t, f, size))
            .Max();
        c.Y = c.Left + widest + 6 > c.Right - 170 ? afterRecipient + 8 : top;
        c.KeyValues(Parts.MetaRows(ctx), f, size - 0.5, c.Right - 170, valueRight: c.Right);
        c.Y = Math.Max(afterRecipient, c.Y) + 18;
        var (cols, rows) = Parts.ItemsTable(ctx, c.Width, compact: true, withPosition: false);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size - 0.5,
                HeaderColor = ctx.Accent,
                RuleColor = "#dddddd",
            }
        );
        c.Gap(10);
        c.EnsureSpace(60);
        Parts.TotalsBlock(c, ctx, c.Right - 190, c.Right, size, fill: "#f3f3f3");
        c.Gap(12);
        Parts.VatNote(c, ctx, size - 1);
        Parts.PaymentNote(c, ctx, size - 1);
        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }

    private static IEnumerable<string> SplitIban(string formatted)
    {
        var groups = formatted.Split(' ');
        var half = (groups.Length + 1) / 2;
        yield return string.Join(' ', groups.Take(half));
        if (groups.Length > half)
        {
            yield return string.Join(' ', groups.Skip(half));
        }
    }
}

/// <summary>Two-column header (issuer left, meta right), zebra table, boxed totals.</summary>
public sealed class InvoiceTwoColumn : ILayoutFamily
{
    public string Name => "invoice_two_column";

    public DocumentClass Class => DocumentClass.Invoice;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var page = r.Chance(0.8) ? PageSize.A4 : PageSize.Letter;
        var c = new Composer(ctx.Fonts, page, 50, 46, 50, 56);
        var size = r.Pick([8.5, 9.0, 9.5]);
        var top = c.Y;
        c.Logo(
            c.Left,
            top,
            34,
            ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            ctx.Accent,
            Parts.Initials(ctx.Spec.Issuer.Name),
            f
        );
        c.Y = top + (ctx.Spec.Style.LogoKind == "none" ? 0 : 42);
        Parts.IssuerBlock(c, ctx, c.Left, size - 0.5);
        var leftBottom = c.Y;
        c.Y = top;
        c.Line(Parts.InvoiceTitle(ctx), f.Bold, 18, null, color: ctx.Accent, align: Align.Right);
        c.Gap(6);
        c.KeyValues(
            Parts.MetaRows(ctx),
            f,
            size,
            c.Right - 190,
            valueRight: c.Right,
            boldLabels: true
        );
        c.KeyValues(Parts.TaxIdRows(ctx), f, size - 1, c.Right - 190, valueRight: c.Right);
        c.Y = Math.Max(leftBottom, c.Y) + 16;
        c.Rule(c.Y, c.Left, c.Right, 1.2, ctx.Accent);
        c.Gap(8);
        c.Line(ctx.L("customer") + ":", f.Bold, size);
        Parts.RecipientLines(c, ctx, c.Left, size);
        c.Gap(14);
        var (cols, rows) = Parts.ItemsTable(ctx, c.Width, compact: false);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                HeaderFill = ctx.Accent,
                HeaderColor = "#ffffff",
                ZebraFill = "#f2f2f2",
                RuleColor = null,
            },
            carry: new CarryOver(ctx.L("carry_over"), cols.Count - 1, Parts.RunningLineSum(ctx))
        );
        c.Gap(10);
        c.EnsureSpace(70);
        var boxTop = c.Y;
        Parts.TotalsBlock(c, ctx, c.Right - 200, c.Right - 6, size + 0.5);
        c.Rect(c.Right - 208, boxTop - 4, 208, c.Y - boxTop + 6, null, ctx.Accent, 0.8);
        c.Gap(14);
        Parts.VatNote(c, ctx, size - 0.5);
        Parts.PaymentNote(c, ctx, size - 0.5);
        Parts.PageNumbers(c, ctx);
        return c.Build();
    }
}

/// <summary>Wholesale-style invoice: dense grid table, VAT breakdown table, carry-over rows.</summary>
public sealed class InvoiceTableHeavy : ILayoutFamily
{
    public string Name => "invoice_table_heavy";

    public DocumentClass Class => DocumentClass.Invoice;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var c = new Composer(ctx.Fonts, PageSize.A4, 36, 36, 36, 50);
        var size = r.Pick([7.5, 8.0]);
        c.Rect(c.Left, c.Y, c.Width, 30, "#e6e6e6");
        c.Text(
            c.Left + 8,
            c.Y + 20,
            ctx.Spec.Issuer.Name,
            f.Bold,
            13,
            Tag.Value(FieldPaths.IssuerName),
            ctx.Accent
        );
        c.Text(
            c.Right - 8,
            c.Y + 20,
            Parts.InvoiceTitle(ctx),
            f.Bold,
            13,
            null,
            "#000000",
            Align.Right
        );
        c.Y += 38;
        var top = c.Y;
        Parts.RecipientLines(c, ctx, c.Left, size + 1);
        var leftBottom = c.Y;
        c.Y = top;
        c.KeyValues(
            [.. Parts.MetaRows(ctx), .. Parts.TaxIdRows(ctx)],
            f,
            size,
            c.Left + (c.Width / 2),
            valueX: c.Left + (c.Width / 2) + 95
        );
        c.Y = Math.Max(leftBottom, c.Y) + 12;
        var (cols, rows) = Parts.ItemsTable(ctx, c.Width, compact: true);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                HeaderFill = "#d9d9d9",
                Grid = true,
                RuleColor = "#888888",
                Padding = 2.5,
            },
            carry: new CarryOver(ctx.L("carry_over"), cols.Count - 1, Parts.RunningLineSum(ctx))
        );
        c.Gap(10);
        if (
            ctx.ShowsVat
            && ctx.Spec.PrintedVatTotal is null
            && !ctx.Hard("two_totals")
            && !ctx.Hard("correction_overlay")
        )
        {
            // A separate VAT breakdown table: rate, net, VAT, gross per group.
            var vcols = new List<Column>
            {
                new(ctx.L("vat_rate"), 60, Align.Right),
                new(ctx.L("net"), 90, Align.Right),
                new(ctx.L("vat"), 90, Align.Right),
                new(ctx.L("gross"), 90, Align.Right),
            };
            var vrows = t
                .VatGroups.Select(
                    (g, i) =>
                        new[]
                        {
                            new Cell(fmt.Percent(g.Rate), Tag.Value(FieldPaths.Vat(i, "rate"))),
                            new Cell(fmt.Money(g.Net, false), Tag.Value(FieldPaths.Vat(i, "net"))),
                            new Cell(fmt.Money(g.Vat, false), Tag.Value(FieldPaths.Vat(i, "vat"))),
                            new Cell(
                                fmt.Money(g.Gross, false),
                                Tag.Value(FieldPaths.Vat(i, "gross"))
                            ),
                        }
                )
                .ToList();
            c.EnsureSpace(20 + (vrows.Count * 14));
            c.Table(
                vcols,
                vrows,
                new TableStyle
                {
                    Font = f,
                    Size = size,
                    Grid = true,
                    RuleColor = "#888888",
                    Padding = 2.5,
                },
                x: c.Left
            );
            c.Gap(8);
            c.EnsureSpace(40);
            var lh = Composer.LineHeight(size + 1.5);
            c.Text(
                c.Right - 200,
                c.Y + c.Ascent(f, size + 1.5),
                ctx.L("net"),
                f,
                size + 1.5,
                Tag.Label(FieldPaths.NetTotal)
            );
            c.Text(
                c.Right,
                c.Y + c.Ascent(f, size + 1.5),
                fmt.Money(t.NetTotal),
                f,
                size + 1.5,
                Tag.Value(FieldPaths.NetTotal),
                align: Align.Right
            );
            c.Y += lh;
            c.Text(
                c.Right - 200,
                c.Y + c.Ascent(f, size + 1.5),
                ctx.L("vat"),
                f,
                size + 1.5,
                Tag.Label(FieldPaths.VatTotal)
            );
            c.Text(
                c.Right,
                c.Y + c.Ascent(f, size + 1.5),
                fmt.Money(t.VatTotal),
                f,
                size + 1.5,
                Tag.Value(FieldPaths.VatTotal),
                align: Align.Right
            );
            c.Y += lh;
            c.Text(
                c.Right - 200,
                c.Y + c.Ascent(f.Bold, size + 1.5),
                ctx.L("gross"),
                f.Bold,
                size + 1.5,
                Tag.Label(FieldPaths.GrossTotal)
            );
            c.Text(
                c.Right,
                c.Y + c.Ascent(f.Bold, size + 1.5),
                fmt.Money(t.GrossTotal),
                f.Bold,
                size + 1.5,
                Tag.Value(FieldPaths.GrossTotal),
                align: Align.Right
            );
            c.Y += lh;
        }
        else
        {
            c.EnsureSpace(50);
            Parts.TotalsBlock(c, ctx, c.Right - 200, c.Right, size + 1.5);
        }

        c.Gap(8);
        Parts.VatNote(c, ctx, size);
        Parts.PaymentNote(c, ctx, size);
        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }
}

/// <summary>Minimal freelancer invoice: large name, plain text, almost no rules.</summary>
public sealed class InvoiceMinimal : ILayoutFamily
{
    public string Name => "invoice_minimal";

    public DocumentClass Class => DocumentClass.Invoice;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var page = r.Chance(0.25) ? PageSize.A5 : PageSize.A4;
        var small = page == PageSize.A5;
        var c = new Composer(
            ctx.Fonts,
            page,
            small ? 36 : 64,
            small ? 34 : 56,
            small ? 36 : 64,
            small ? 40 : 60
        );
        var size = small ? 8.0 : r.Pick([10.0, 10.5]);
        c.Line(ctx.Spec.Issuer.Name, f, small ? 16 : 24, Tag.Value(FieldPaths.IssuerName));
        var issuer = ctx.Spec.Issuer;
        var contact = string.Join(
            " · ",
            new[]
            {
                Parts.AddressLine1(issuer.Address),
                Parts.AddressLine2(issuer.Address),
                issuer.Email,
            }.Where(s => !string.IsNullOrEmpty(s))
        );
        c.Paragraph([new(contact)], f, size - 1.5, color: "#666666");
        c.Gap(small ? 12 : 26);
        Parts.RecipientLines(c, ctx, c.Left, size);
        c.Gap(small ? 10 : 20);
        c.Line(Parts.InvoiceTitle(ctx), f.Bold, size + 3);
        c.Gap(4);
        c.KeyValues(
            Parts.MetaRows(ctx),
            f,
            size - 0.5,
            c.Left,
            valueX: c.Left + (small ? 85 : 120),
            labelColor: "#666666"
        );
        c.Gap(small ? 10 : 18);
        var (cols, rows) = Parts.ItemsTable(ctx, c.Width, compact: true, withPosition: false);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size - 1,
                RuleColor = null,
                HeaderBold = false,
                HeaderColor = "#666666",
            }
        );
        c.Rule(c.Y + 2, c.Left, c.Right, 0.4, "#bbbbbb");
        c.Gap(10);
        c.EnsureSpace(50);
        Parts.TotalsBlock(c, ctx, c.Right - (small ? 150 : 190), c.Right, size - 0.5);
        c.Gap(small ? 8 : 16);
        Parts.VatNote(c, ctx, size - 1.5);
        Parts.PaymentNote(c, ctx, size - 1.5);
        var ids = Parts.TaxIdRows(ctx);
        if (ids.Count > 0)
        {
            c.Gap(6);
            c.KeyValues(ids, f, size - 2, c.Left, valueX: c.Left + 80, labelColor: "#666666");
        }

        Parts.PageNumbers(c, ctx, 6.5);
        return c.Build();
    }
}

/// <summary>English-style invoice: "INVOICE", Bill to, terms, often Letter size.</summary>
public sealed class InvoiceEnglish : ILayoutFamily
{
    public string Name => "invoice_english";

    public DocumentClass Class => DocumentClass.Invoice;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var page = r.Chance(0.5) ? PageSize.Letter : PageSize.A4;
        var c = new Composer(ctx.Fonts, page, 54, 50, 54, 54);
        var size = r.Pick([9.0, 9.5, 10.0]);
        var top = c.Y;
        c.Line(Parts.InvoiceTitle(ctx).ToUpperInvariant(), f.Bold, 26, null, color: ctx.Accent);
        c.Gap(6);
        Parts.IssuerBlock(c, ctx, c.Left, size - 0.5, nameBold: true);
        var leftBottom = c.Y;
        c.Y = top + 4;
        c.Logo(
            c.Right - 44,
            top,
            44,
            ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            ctx.Accent,
            Parts.Initials(ctx.Spec.Issuer.Name),
            f
        );
        c.Y = top + 56;
        c.KeyValues(
            Parts.MetaRows(ctx),
            f,
            size,
            c.Right - 200,
            valueRight: c.Right,
            boldLabels: true
        );
        c.Y = Math.Max(leftBottom, c.Y) + 18;
        c.Line(ctx.L("customer").ToUpperInvariant(), f.Bold, size - 1, null, color: "#777777");
        Parts.RecipientLines(c, ctx, c.Left, size);
        c.Gap(16);
        var (cols, rows) = Parts.ItemsTable(ctx, c.Width, compact: false, withPosition: false);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size - 0.5,
                HeaderFill = "#222222",
                HeaderColor = "#ffffff",
                RuleColor = "#cccccc",
            },
            carry: new CarryOver(ctx.L("carry_over"), cols.Count - 1, Parts.RunningLineSum(ctx))
        );
        c.Gap(10);
        c.EnsureSpace(60);
        Parts.TotalsBlock(c, ctx, c.Right - 200, c.Right, size);
        c.Gap(14);
        Parts.VatNote(c, ctx, size - 1);
        Parts.PaymentNote(c, ctx, size - 1);
        c.KeyValues(Parts.TaxIdRows(ctx), f, size - 1.5, c.Left, valueX: c.Left + 70);
        c.Gap(6);
        c.Line(
            r.Pick(["Thank you for your business!", "Payment terms: 14 days net.", "Thank you."]),
            f,
            size - 1,
            null,
            color: "#555555"
        );
        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }
}

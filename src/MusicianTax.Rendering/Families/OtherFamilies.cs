using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Rendering.Families;

/// <summary>Shared text of contracts.</summary>
internal static class ContractText
{
    public static bool Teaching(RenderContext ctx) => ctx.Spec.Subtype == "teaching_agreement";

    public static string Title(RenderContext ctx) =>
        (Teaching(ctx), ctx.Locale.LabelVariant % 3) switch
        {
            (true, 0) => "Unterrichtsvertrag",
            (true, 1) => "Honorarvereinbarung Musikunterricht",
            (true, _) => "Vereinbarung über freie Mitarbeit",
            (false, 0) => "Gastspielvertrag",
            (false, 1) => "Künstlervertrag",
            (false, _) => "Honorarvertrag für eine Musikdarbietung",
        };

    /// <summary>The service sentence with the date(s) tagged.</summary>
    public static List<Seg> Service(RenderContext ctx)
    {
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        if (Teaching(ctx))
        {
            return
            [
                new("Der Auftragnehmer erteilt Instrumentalunterricht im Zeitraum vom"),
                new(fmt.Date(t.ServiceStart), Tag.Value(FieldPaths.ServiceStart)),
                new("bis"),
                new(fmt.Date(t.ServiceEnd), Tag.Value(FieldPaths.ServiceEnd)),
                new($"im Umfang von {fmt.Quantity(t.Lines[0].Quantity)} Unterrichtsstunden."),
            ];
        }

        return
        [
            new($"Der Künstler ({ctx.Spec.MusicianProfile}) wirkt am"),
            new(fmt.Date(t.ServiceStart), Tag.Value(FieldPaths.ServiceStart)),
            new(
                $"bei der Veranstaltung „{ctx.Spec.Subject}“ mit. Die Darbietung dauert ca. {ctx.Rng.Pick([60, 75, 90, 120])} Minuten."
            ),
        ];
    }

    public static List<Seg> Fee(RenderContext ctx)
    {
        var t = ctx.Txn;
        var segs = new List<Seg>
        {
            new(
                Teaching(ctx)
                    ? "Die Vergütung beträgt insgesamt"
                    : "Der Künstler erhält eine Gage von"
            ),
        };
        segs.Add(new Seg(ctx.Fmt.Money(t.GrossTotal), Tag.Value(FieldPaths.GrossTotal)));
        if (Teaching(ctx))
        {
            segs.Add(
                new Seg($"({ctx.Fmt.UnitPrice(t.Lines[0].UnitPrice, t.Currency)} je Stunde).")
            );
        }
        else
        {
            segs.Add(
                new Seg(
                    ctx.Rng.Pick([
                        "zuzüglich gesetzlicher Umsatzsteuer, sofern diese anfällt.",
                        "inklusive aller Nebenkosten.",
                        "zahlbar nach der Veranstaltung.",
                    ])
                )
            );
        }

        var note = Labels.VatTreatment(t.PrintedVatTreatment, ctx.Locale);
        if (note.Length > 0)
        {
            segs.Add(new Seg(note, Tag.Value(FieldPaths.VatTreatment)));
        }

        return segs;
    }

    public static readonly string[] Clauses =
    [
        "Bei Ausfall der Veranstaltung aus Gründen, die der Veranstalter zu vertreten hat, ist die volle Gage geschuldet.",
        "Der Veranstalter stellt einen geeigneten, beheizten Raum sowie die vereinbarte Technik zur Verfügung.",
        "Ton- und Bildaufnahmen bedürfen der vorherigen schriftlichen Zustimmung.",
        "Die Abführung der Künstlersozialabgabe obliegt dem Veranstalter.",
        "Änderungen und Ergänzungen dieses Vertrages bedürfen der Schriftform.",
        "Die Vergütung wird innerhalb von 14 Tagen nach Leistungserbringung überwiesen.",
        "Für verlorene oder beschädigte Instrumente haftet jede Partei selbst.",
        "Gerichtsstand ist der Sitz des Veranstalters.",
    ];

    public static void Parties(Composer c, RenderContext ctx, double size)
    {
        var issuer = ctx.Spec.Issuer;
        var r = ctx.Spec.Recipient;
        c.Paragraph(
            [
                new("zwischen"),
                new(issuer.Name, Tag.Value(FieldPaths.IssuerName)),
                new(
                    $", {Parts.AddressLine1(issuer.Address)}, {Parts.AddressLine2(issuer.Address)} – im Folgenden „{(Teaching(ctx) ? "Auftraggeber" : "Veranstalter")}“ –"
                ),
            ],
            ctx.Font,
            size
        );
        c.Gap(4);
        c.Paragraph(
            [
                new("und"),
                new(r.Name, Tag.Value(FieldPaths.RecipientName)),
                new(
                    $", {Parts.AddressLine1(r.Address)}, {Parts.AddressLine2(r.Address)} – im Folgenden „{(Teaching(ctx) ? "Auftragnehmer" : "Künstler")}“ –"
                ),
            ],
            ctx.Font,
            size
        );
    }

    public static void Signatures(Composer c, RenderContext ctx, double size)
    {
        c.EnsureSpace(70);
        c.Gap(24);
        var y = c.Y;
        var bl = y + c.Ascent(ctx.Font, size);
        var x = c.Left;
        x +=
            c.Text(x, bl, ctx.Spec.Issuer.Address.City + ", den", ctx.Font, size)
            + c.Measure(" ", ctx.Font, size);
        c.Text(
            x,
            bl,
            ctx.Fmt.Date(ctx.Spec.DocumentDate),
            ctx.Font,
            size,
            Tag.Value(FieldPaths.DocumentDate)
        );
        c.Y += 34;
        c.Rule(c.Y, c.Left, c.Left + 180, 0.4, "#555555");
        c.Rule(c.Y, c.Right - 180, c.Right, 0.4, "#555555");
        c.Text(
            c.Left,
            c.Y + 9,
            Teaching(ctx) ? "Auftraggeber" : "Veranstalter",
            ctx.Font,
            7,
            null,
            "#555555"
        );
        c.Text(
            c.Right - 180,
            c.Y + 9,
            Teaching(ctx) ? "Auftragnehmer" : "Künstler",
            ctx.Font,
            7,
            null,
            "#555555"
        );
        c.Y += 14;
    }

    public static void Number(Composer c, RenderContext ctx, double size, Align align = Align.Right)
    {
        if (ctx.Spec.DocumentNumber is { } n && !ctx.Absent(FieldPaths.DocumentNumber))
        {
            var bl = c.Y + c.Ascent(ctx.Font, size);
            var label = ctx.L("contract_number");
            if (align == Align.Right)
            {
                var w = c.Text(
                    c.Right,
                    bl,
                    n,
                    ctx.Font,
                    size,
                    Tag.Value(FieldPaths.DocumentNumber),
                    align: Align.Right
                );
                c.Text(
                    c.Right - w - 4,
                    bl,
                    label,
                    ctx.Font,
                    size,
                    Tag.Label(FieldPaths.DocumentNumber),
                    align: Align.Right
                );
            }
            else
            {
                var w = c.Text(
                    c.Left,
                    bl,
                    label,
                    ctx.Font,
                    size,
                    Tag.Label(FieldPaths.DocumentNumber)
                );
                c.Text(c.Left + w + 4, bl, n, ctx.Font, size, Tag.Value(FieldPaths.DocumentNumber));
            }

            c.Y += Composer.LineHeight(size);
        }
    }
}

/// <summary>A prose contract with running paragraphs.</summary>
public sealed class ContractProse : ILayoutFamily
{
    public string Name => "contract_prose";

    public DocumentClass Class => DocumentClass.Contract;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var c = new Composer(ctx.Fonts, PageSize.A4, 72, 60, 72, 60);
        var size = r.Pick([10.0, 10.5, 11.0]);
        ContractText.Number(c, ctx, size - 1.5);
        c.Gap(10);
        c.Line(ContractText.Title(ctx), ctx.Font.Bold, 16, null, align: Align.Center);
        c.Gap(12);
        ContractText.Parties(c, ctx, size);
        c.Gap(10);
        c.Paragraph(ContractText.Service(ctx), ctx.Font, size);
        c.Gap(6);
        c.Paragraph(ContractText.Fee(ctx), ctx.Font, size);
        foreach (var clause in r.Sample(ContractText.Clauses, r.Between(3, 6)))
        {
            c.Gap(6);
            c.Paragraph([new(clause)], ctx.Font, size);
        }

        ContractText.Signatures(c, ctx, size);
        Parts.PageNumbers(c, ctx);
        return c.Build();
    }
}

/// <summary>A contract with numbered sections (§ 1, § 2, …).</summary>
public sealed class ContractNumbered : ILayoutFamily
{
    public string Name => "contract_numbered";

    public DocumentClass Class => DocumentClass.Contract;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var c = new Composer(ctx.Fonts, PageSize.A4, 64, 50, 64, 60);
        var size = r.Pick([9.0, 9.5, 10.0]);
        c.Line(ctx.Spec.Issuer.Name, ctx.Font.Bold, 11, null, color: ctx.Accent);
        ContractText.Number(c, ctx, size - 1, Align.Left);
        c.Gap(14);
        c.Line(ContractText.Title(ctx).ToUpperInvariant(), ctx.Font.Bold, 14);
        c.Gap(8);
        ContractText.Parties(c, ctx, size);
        var sections = new List<(string Title, List<Seg> Body)>
        {
            ("Vertragsgegenstand", ContractText.Service(ctx)),
            ("Vergütung", ContractText.Fee(ctx)),
        };
        sections.AddRange(
            r.Sample(ContractText.Clauses, r.Between(2, 5))
                .Select(
                    (cl, i) =>
                        (
                            new[]
                            {
                                "Ausfall",
                                "Technik",
                                "Aufnahmen",
                                "Schlussbestimmungen",
                                "Haftung",
                            }[i % 5],
                            new List<Seg> { new(cl) }
                        )
                )
        );
        for (var i = 0; i < sections.Count; i++)
        {
            c.Gap(10);
            c.EnsureSpace(40);
            c.Line($"§ {i + 1} {sections[i].Title}", ctx.Font.Bold, size + 0.5);
            c.Paragraph(sections[i].Body, ctx.Font, size, c.Left + 14);
        }

        ContractText.Signatures(c, ctx, size);
        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }
}

/// <summary>A form-like contract: boxed fields first, short terms after.</summary>
public sealed class ContractForm : ILayoutFamily
{
    public string Name => "contract_form";

    public DocumentClass Class => DocumentClass.Contract;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 50, 44, 50, 50);
        var size = 9.0;
        c.Rect(c.Left, c.Y, c.Width, 28, ctx.Accent);
        c.Text(c.Left + 10, c.Y + 19, ContractText.Title(ctx), f.Bold, 13, null, "#ffffff");
        c.Y += 38;
        var rows = new List<(string Label, string Value, string Field)>
        {
            (
                ContractText.Teaching(ctx) ? "Auftraggeber" : "Veranstalter",
                ctx.Spec.Issuer.Name,
                FieldPaths.IssuerName
            ),
            (
                ContractText.Teaching(ctx) ? "Lehrkraft" : "Künstler/in",
                ctx.Spec.Recipient.Name,
                FieldPaths.RecipientName
            ),
            (
                ContractText.Teaching(ctx) ? "Beginn" : "Termin",
                fmt.Date(t.ServiceStart),
                FieldPaths.ServiceStart
            ),
        };
        if (t.ServiceEnd != t.ServiceStart)
        {
            rows.Add(("Ende", fmt.Date(t.ServiceEnd), FieldPaths.ServiceEnd));
        }

        rows.Add((ctx.L("fee"), fmt.Money(t.GrossTotal), FieldPaths.GrossTotal));
        if (ctx.Spec.DocumentNumber is { } n && !ctx.Absent(FieldPaths.DocumentNumber))
        {
            rows.Add((ctx.L("contract_number"), n, FieldPaths.DocumentNumber));
        }

        var lh = 22.0;
        foreach (var (label, value, field) in rows)
        {
            c.Rect(c.Left, c.Y, c.Width, lh, null, "#999999", 0.5);
            c.Rect(c.Left, c.Y, 140, lh, "#f1f1f1", "#999999", 0.5);
            var bl = c.Y + 14;
            c.Text(c.Left + 6, bl, label, f, size, Tag.Label(field), "#444444");
            c.Text(c.Left + 148, bl, value, f, size + 1, Tag.Value(field));
            c.Y += lh;
        }

        c.Gap(6);
        var veranstaltung = ContractText.Teaching(ctx)
            ? $"Unterricht an der {ctx.Spec.Subject}"
            : $"Veranstaltung: {ctx.Spec.Subject}";
        c.Line(veranstaltung, f, size, null, color: "#444444");
        var note = Labels.VatTreatment(t.PrintedVatTreatment, ctx.Locale);
        if (note.Length > 0)
        {
            c.Paragraph([new(note, Tag.Value(FieldPaths.VatTreatment))], f, size - 0.5);
        }

        c.Gap(10);
        c.Line("Vertragsbedingungen", f.Bold, size);
        foreach (
            var (clause, i) in r.Sample(ContractText.Clauses, r.Between(3, 5))
                .Select((x, i) => (x, i))
        )
        {
            c.Paragraph([new($"{i + 1}. {clause}")], f, size - 0.5);
            c.Gap(2);
        }

        ContractText.Signatures(c, ctx, size);
        return c.Build();
    }
}

// ---- Royalty statements ------------------------------------------------------------------

internal static class RoyaltyParts
{
    public static (List<Column>, List<Cell[]>) Table(RenderContext ctx, double width)
    {
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var cols = new List<Column>
        {
            new(ctx.L("works"), width - 70 - 70 - 80, Align.Left, Wrap: true),
            new(ctx.L("uses"), 70, Align.Right),
            new(ctx.L("per_use"), 70, Align.Right),
            new(ctx.L("amount"), 80, Align.Right),
        };
        var rows = t
            .Lines.Select(
                (l, i) =>
                    new[]
                    {
                        new Cell(l.Description, Tag.Value(FieldPaths.Line(i, "description"))),
                        new Cell(
                            fmt.Quantity(l.Quantity),
                            Tag.Value(FieldPaths.Line(i, "quantity"))
                        ),
                        new Cell(
                            fmt.UnitPrice(l.UnitPrice, t.Currency),
                            Tag.Value(FieldPaths.Line(i, "unit_price"))
                        ),
                        new Cell(
                            fmt.Money(l.LineTotal, false),
                            Tag.Value(FieldPaths.Line(i, "line_total"))
                        ),
                    }
            )
            .ToList();
        return (cols, rows);
    }

    public static List<(string, string, string)> Meta(RenderContext ctx)
    {
        var t = ctx.Txn;
        var rows = new List<(string, string, string)>();
        if (ctx.Spec.DocumentNumber is { } n)
        {
            rows.Add((ctx.L("member_number"), n, FieldPaths.DocumentNumber));
        }

        rows.Add((ctx.L("date"), ctx.Fmt.Date(ctx.Spec.DocumentDate), FieldPaths.DocumentDate));
        rows.Add((ctx.L("period"), ctx.Fmt.Date(t.ServiceStart), FieldPaths.ServiceStart));
        rows.Add(("–", ctx.Fmt.Date(t.ServiceEnd), FieldPaths.ServiceEnd));
        return rows;
    }

    public static void Total(Composer c, RenderContext ctx, double size, double labelX)
    {
        var f = ctx.Font.Bold;
        var bl = c.Y + c.Ascent(f, size);
        var label = ctx.L("distribution");
        var amount = ctx.Fmt.Money(ctx.Txn.GrossTotal);
        // A wide font would run the label into the amount: move the label left.
        var overlap =
            labelX + c.Measure(label, f, size) + 6 - (c.Right - c.Measure(amount, f, size));
        if (overlap > 0)
        {
            labelX -= overlap;
        }

        c.Text(labelX, bl, label, f, size, Tag.Label(FieldPaths.GrossTotal));
        c.Text(c.Right, bl, amount, f, size, Tag.Value(FieldPaths.GrossTotal), align: Align.Right);
        c.Y += Composer.LineHeight(size);
    }
}

/// <summary>A landscape table of works and amounts.</summary>
public sealed class RoyaltyLandscape : ILayoutFamily
{
    public string Name => "royalty_landscape";

    public DocumentClass Class => DocumentClass.RoyaltyStatement;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4Landscape, 46, 36, 46, 44);
        var size = 8.0;
        var top = c.Y;
        c.Line(
            ctx.Spec.Issuer.Name,
            f.Bold,
            13,
            Tag.Value(FieldPaths.IssuerName),
            color: ctx.Accent
        );
        c.Line(ctx.English ? "Royalty statement" : "Abrechnung / Ausschüttung", f, 11);
        c.Gap(4);
        Parts.RecipientLines(c, ctx, c.Left, size + 1);
        var lb = c.Y;
        c.Y = top;
        c.KeyValues(RoyaltyParts.Meta(ctx), f, size + 0.5, c.Right - 230, valueRight: c.Right);
        c.Y = Math.Max(lb, c.Y) + 12;
        var (cols, rows) = RoyaltyParts.Table(ctx, c.Width);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                HeaderFill = "#dfe7ef",
                RuleColor = "#c0c0c0",
                ZebraFill = "#f7f7f7",
            },
            carry: new CarryOver(ctx.L("carry_over"), 3, Parts.RunningLineSum(ctx))
        );
        c.Gap(6);
        RoyaltyParts.Total(c, ctx, size + 2, c.Right - 260);
        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }
}

/// <summary>A portrait statement with a summary box above the table.</summary>
public sealed class RoyaltyPortrait : ILayoutFamily
{
    public string Name => "royalty_portrait";

    public DocumentClass Class => DocumentClass.RoyaltyStatement;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 54, 44, 54, 50);
        var size = 8.5;
        c.Logo(
            c.Left,
            c.Y,
            30,
            ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            ctx.Accent,
            Parts.Initials(ctx.Spec.Issuer.Name),
            f
        );
        c.Y += ctx.Spec.Style.LogoKind == "none" ? 0 : 36;
        c.Line(ctx.Spec.Issuer.Name, f.Bold, 12, Tag.Value(FieldPaths.IssuerName));
        c.Gap(12);
        Parts.RecipientLines(c, ctx, c.Left, size + 1);
        c.Gap(12);
        var boxTop = c.Y;
        c.KeyValues(RoyaltyParts.Meta(ctx), f, size + 0.5, c.Left + 8, valueX: c.Left + 130);
        RoyaltyParts.Total(c, ctx, size + 2, c.Left + 8);
        c.Rect(c.Left, boxTop - 5, c.Width, c.Y - boxTop + 8, null, ctx.Accent, 0.8);
        c.Gap(14);
        var (cols, rows) = RoyaltyParts.Table(ctx, c.Width);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                RuleColor = "#bbbbbb",
            },
            carry: new CarryOver(ctx.L("carry_over"), 3, Parts.RunningLineSum(ctx))
        );
        c.Gap(8);
        c.Paragraph(
            [
                new(
                    "Die Ausschüttung erfolgt auf das hinterlegte Konto. Diese Abrechnung wurde maschinell erstellt."
                ),
            ],
            f,
            size - 0.5,
            color: "#555555"
        );
        Parts.PageNumbers(c, ctx);
        return c.Build();
    }
}

/// <summary>A short summary letter with a compact list of works.</summary>
public sealed class RoyaltySummary : ILayoutFamily
{
    public string Name => "royalty_summary";

    public DocumentClass Class => DocumentClass.RoyaltyStatement;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        var c = new Composer(ctx.Fonts, PageSize.A4, 66, 50, 66, 56);
        var size = 9.5;
        Parts.IssuerBlock(c, ctx, c.Right, size - 1.5, Align.Right, contact: false);
        Parts.AddressWindow(c, ctx, c.Left, 130, size);
        c.Gap(20);
        c.KeyValues(RoyaltyParts.Meta(ctx), f, size - 0.5, c.Left, valueX: c.Left + 120);
        c.Gap(10);
        c.Paragraph(
            [
                new(
                    ctx.English
                        ? "For the period above we credit you the following distribution:"
                        : "für den oben genannten Zeitraum schreiben wir Ihnen folgende Ausschüttung gut:"
                ),
            ],
            f,
            size
        );
        c.Gap(6);
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            c.EnsureSpace(14);
            var bl = c.Y + c.Ascent(f, size - 0.5);
            c.Text(
                c.Left + 10,
                bl,
                l.Description,
                f,
                size - 0.5,
                Tag.Value(FieldPaths.Line(i, "description"))
            );
            c.Text(
                c.Right,
                bl,
                fmt.Money(l.LineTotal, false),
                f,
                size - 0.5,
                Tag.Value(FieldPaths.Line(i, "line_total")),
                align: Align.Right
            );
            c.Y += Composer.LineHeight(size - 0.5);
        }

        c.Rule(c.Y + 1, c.Right - 200, c.Right, 0.6);
        c.Gap(4);
        RoyaltyParts.Total(c, ctx, size + 1, c.Right - 200);
        c.Gap(12);
        c.Line(ctx.English ? "Kind regards" : "Mit freundlichen Grüßen", f, size);
        Parts.PageNumbers(c, ctx);
        return c.Build();
    }
}

// ---- Insurance ---------------------------------------------------------------------------

internal static class InsuranceParts
{
    public static string Title(RenderContext ctx) =>
        ctx.Spec.Subtype == "policy_schedule"
            ? (ctx.English ? "Policy schedule" : "Versicherungsschein / Nachtrag")
            : (ctx.English ? "Premium notice" : "Beitragsrechnung");

    public static List<(string, string, string)> Meta(RenderContext ctx)
    {
        var t = ctx.Txn;
        var rows = new List<(string, string, string)>();
        if (ctx.Spec.DocumentNumber is { } n)
        {
            rows.Add((ctx.L("policy_number"), n, FieldPaths.DocumentNumber));
        }

        rows.Add((ctx.L("date"), ctx.Fmt.Date(ctx.Spec.DocumentDate), FieldPaths.DocumentDate));
        rows.Add(
            (
                ctx.English ? "Cover from" : "Versicherungsbeginn",
                ctx.Fmt.Date(t.ServiceStart),
                FieldPaths.ServiceStart
            )
        );
        rows.Add(
            (
                ctx.English ? "Cover until" : "Ablauf",
                ctx.Fmt.Date(t.ServiceEnd),
                FieldPaths.ServiceEnd
            )
        );
        if (t.DueDate is { } due && !ctx.Absent(FieldPaths.DueDate))
        {
            rows.Add((ctx.L("due_date"), ctx.Fmt.Date(due), FieldPaths.DueDate));
        }

        return rows;
    }

    public static void Premium(Composer c, RenderContext ctx, double size, double labelX)
    {
        var t = ctx.Txn;
        var fmt = ctx.Fmt;
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            var bl = c.Y + c.Ascent(ctx.Font, size);
            c.Text(
                labelX,
                bl,
                l.Description,
                ctx.Font,
                size,
                Tag.Value(FieldPaths.Line(i, "description"))
            );
            c.Text(
                c.Right,
                bl,
                fmt.Money(l.LineTotal),
                ctx.Font,
                size,
                Tag.Value(FieldPaths.Line(i, "line_total")),
                align: Align.Right
            );
            c.Y += Composer.LineHeight(size);
        }

        c.Rule(c.Y + 1, labelX, c.Right, 0.6);
        c.Gap(3);
        var f = ctx.Font.Bold;
        var bl2 = c.Y + c.Ascent(f, size + 1);
        c.Text(labelX, bl2, ctx.L("premium"), f, size + 1, Tag.Label(FieldPaths.GrossTotal));
        c.Text(
            c.Right,
            bl2,
            fmt.Money(t.GrossTotal),
            f,
            size + 1,
            Tag.Value(FieldPaths.GrossTotal),
            align: Align.Right
        );
        c.Y += Composer.LineHeight(size + 1);
    }
}

/// <summary>An insurer's letter with address window and premium lines.</summary>
public sealed class InsuranceLetter : ILayoutFamily
{
    public string Name => "insurance_letter";

    public DocumentClass Class => DocumentClass.Insurance;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 68, 44, 56, 60);
        var size = ctx.Rng.Pick([9.5, 10.0]);
        c.Logo(
            c.Right - 46,
            c.Y,
            46,
            ctx.Spec.Style.LogoKind,
            ctx.Spec.Style.LogoSeed,
            ctx.Accent,
            Parts.Initials(ctx.Spec.Issuer.Name),
            f
        );
        c.Line(
            ctx.Spec.Issuer.Name,
            f.Bold,
            13,
            Tag.Value(FieldPaths.IssuerName),
            color: ctx.Accent
        );
        Parts.AddressWindow(c, ctx, c.Left, 128, size);
        c.Y = 128;
        c.KeyValues(InsuranceParts.Meta(ctx), f, size - 1, c.Right - 190, valueRight: c.Right);
        c.Y = Math.Max(c.Y, 220) + 10;
        c.Line(InsuranceParts.Title(ctx), f.Bold, 13);
        c.Gap(6);
        c.Paragraph(
            [
                new(
                    $"für Ihre Instrumentenversicherung ({ctx.Spec.MusicianProfile}) berechnen wir für den nachstehenden Zeitraum folgenden Beitrag:"
                ),
            ],
            f,
            size
        );
        c.Gap(8);
        InsuranceParts.Premium(c, ctx, size, c.Left);
        c.Gap(10);
        Parts.VatNote(c, ctx, size - 1);
        Parts.PaymentNote(c, ctx, size - 1);
        c.Gap(8);
        c.Line("Mit freundlichen Grüßen", f, size);
        c.Line(ctx.Spec.Issuer.Name, f, size);
        return c.Build();
    }
}

/// <summary>A policy schedule: a grid of policy data and a premium table.</summary>
public sealed class InsuranceSchedule : ILayoutFamily
{
    public string Name => "insurance_schedule";

    public DocumentClass Class => DocumentClass.Insurance;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var t = ctx.Txn;
        var c = new Composer(ctx.Fonts, PageSize.A4, 50, 40, 50, 50);
        var size = 9.0;
        c.Rect(c.Left, c.Y, c.Width, 24, "#eeeeee");
        c.Text(
            c.Left + 8,
            c.Y + 16,
            ctx.Spec.Issuer.Name,
            f.Bold,
            11,
            Tag.Value(FieldPaths.IssuerName),
            ctx.Accent
        );
        c.Text(
            c.Right - 8,
            c.Y + 16,
            InsuranceParts.Title(ctx),
            f,
            11,
            null,
            "#000000",
            Align.Right
        );
        c.Y += 34;
        c.Line(
            ctx.English ? "Policyholder" : "Versicherungsnehmer",
            f.Bold,
            size - 1,
            null,
            color: "#666666"
        );
        Parts.RecipientLines(c, ctx, c.Left, size);
        c.Gap(10);
        var meta = InsuranceParts.Meta(ctx);
        var cols = new List<Column> { new("Angabe", 180), new("Wert", c.Width - 180) };
        var rows = meta.Select(m =>
                new[]
                {
                    new Cell(m.Item1, Tag.Label(m.Item3)),
                    new Cell(m.Item2, Tag.Value(m.Item3)),
                }
            )
            .ToList();
        rows.Add([
            new Cell(ctx.English ? "Insured object" : "Versicherte Sache"),
            new Cell(
                t.Lines[0]
                    .Description.Replace("Instrumentenversicherung ", "", StringComparison.Ordinal)
            ),
        ]);
        rows.Add([
            new Cell(ctx.English ? "Deductible" : "Selbstbeteiligung"),
            new Cell(
                ctx.Fmt.Money(new Money(ctx.Rng.Pick([0L, 10000L, 15000L, 25000L]), t.Currency))
            ),
        ]);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                Grid = true,
                HeaderFill = "#f5f5f5",
                RuleColor = "#aaaaaa",
            }
        );
        c.Gap(14);
        c.Line(ctx.English ? "Premium" : "Beitragsberechnung", f.Bold, size + 1);
        c.Gap(2);
        InsuranceParts.Premium(c, ctx, size, c.Left + 200);
        c.Gap(10);
        Parts.VatNote(c, ctx, size - 1);
        Parts.PageNumbers(c, ctx);
        return c.Build();
    }
}

/// <summary>A compact notice with the amount in a box.</summary>
public sealed class InsuranceNotice : ILayoutFamily
{
    public string Name => "insurance_notice";

    public DocumentClass Class => DocumentClass.Insurance;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var t = ctx.Txn;
        var c = new Composer(ctx.Fonts, PageSize.A5, 34, 30, 34, 34);
        var size = 8.0;
        c.Line(
            ctx.Spec.Issuer.Name,
            f.Bold,
            11,
            Tag.Value(FieldPaths.IssuerName),
            color: ctx.Accent
        );
        c.Line(InsuranceParts.Title(ctx), f, 10);
        c.Gap(6);
        Parts.RecipientLines(c, ctx, c.Left, size);
        c.Gap(8);
        c.KeyValues(InsuranceParts.Meta(ctx), f, size, c.Left, valueX: c.Left + 110);
        c.Gap(8);
        var top = c.Y;
        c.Rect(c.Left, top, c.Width, 34, "#f4f4f4", ctx.Accent, 1);
        c.Text(
            c.Left + 8,
            top + 21,
            ctx.L("premium"),
            f.Bold,
            10,
            Tag.Label(FieldPaths.GrossTotal)
        );
        c.Text(
            c.Right - 8,
            top + 21,
            ctx.Fmt.Money(t.GrossTotal),
            f.Bold,
            12,
            Tag.Value(FieldPaths.GrossTotal),
            align: Align.Right
        );
        c.Y = top + 42;
        for (var i = 0; i < t.Lines.Count; i++)
        {
            var bl = c.Y + c.Ascent(f, size - 0.5);
            c.Text(
                c.Left,
                bl,
                t.Lines[i].Description,
                f,
                size - 0.5,
                Tag.Value(FieldPaths.Line(i, "description")),
                "#444444"
            );
            c.Text(
                c.Right,
                bl,
                ctx.Fmt.Money(t.Lines[i].LineTotal),
                f,
                size - 0.5,
                Tag.Value(FieldPaths.Line(i, "line_total")),
                "#444444",
                Align.Right
            );
            c.Y += Composer.LineHeight(size - 0.5);
        }

        c.Gap(6);
        Parts.VatNote(c, ctx, size - 1);
        Parts.PaymentNote(c, ctx, size - 1);
        return c.Build();
    }
}

// ---- Administrative ----------------------------------------------------------------------

internal static class AdminParts
{
    public static bool Contribution(RenderContext ctx) => ctx.Spec.Subtype == "contribution_notice";

    public static string Title(RenderContext ctx) =>
        Contribution(ctx)
            ? "Bescheid über die Beitragshöhe"
            : "Bescheid über Vorauszahlungen zur Einkommensteuer";

    public static List<(string, string, string)> Meta(RenderContext ctx)
    {
        var rows = new List<(string, string, string)>();
        if (ctx.Spec.DocumentNumber is { } n)
        {
            rows.Add(
                (
                    Contribution(ctx) ? ctx.L("member_number") : ctx.L("file_number"),
                    n,
                    FieldPaths.DocumentNumber
                )
            );
        }

        rows.Add((ctx.L("date"), ctx.Fmt.Date(ctx.Spec.DocumentDate), FieldPaths.DocumentDate));
        return rows;
    }

    public static List<Seg> Body(RenderContext ctx)
    {
        var t = ctx.Txn;
        var l = t.Lines[0];
        var fmt = ctx.Fmt;
        return Contribution(ctx)
            ?
            [
                new("Ab dem"),
                new(fmt.Date(t.ServiceStart), Tag.Value(FieldPaths.ServiceStart)),
                new("beträgt Ihr monatlicher Beitrag zur Kranken-, Pflege- und Rentenversicherung"),
                new(
                    fmt.UnitPrice(l.UnitPrice, t.Currency),
                    Tag.Value(FieldPaths.Line(0, "unit_price"))
                ),
                new(
                    "Euro. Der Beitrag ist jeweils zum 15. des Monats fällig. Grundlage ist das von Ihnen gemeldete voraussichtliche Arbeitseinkommen."
                ),
            ]
            :
            [
                new("Die Vorauszahlungen werden ab dem"),
                new(fmt.Date(t.ServiceStart), Tag.Value(FieldPaths.ServiceStart)),
                new("auf"),
                new(
                    fmt.UnitPrice(l.UnitPrice, t.Currency),
                    Tag.Value(FieldPaths.Line(0, "unit_price"))
                ),
                new(
                    "Euro je Quartal festgesetzt. Fällig sind sie jeweils am 10. März, 10. Juni, 10. September und 10. Dezember."
                ),
            ];
    }

    public static void Summary(Composer c, RenderContext ctx, double size, double labelX)
    {
        var t = ctx.Txn;
        var l = t.Lines[0];
        var fmt = ctx.Fmt;
        var bl = c.Y + c.Ascent(ctx.Font, size);
        c.Text(
            labelX,
            bl,
            l.Description,
            ctx.Font,
            size,
            Tag.Value(FieldPaths.Line(0, "description"))
        );
        var x = c.Right - 190;
        x +=
            c.Text(
                x,
                bl,
                fmt.Quantity(l.Quantity),
                ctx.Font,
                size,
                Tag.Value(FieldPaths.Line(0, "quantity"))
            ) + c.Measure(" ", ctx.Font, size);
        c.Text(x, bl, l.Unit, ctx.Font, size, null);
        c.Text(
            c.Right,
            bl,
            fmt.Money(l.LineTotal),
            ctx.Font,
            size,
            Tag.Value(FieldPaths.Line(0, "line_total")),
            align: Align.Right
        );
        c.Y += Composer.LineHeight(size);
        c.Rule(c.Y + 1, labelX, c.Right, 0.6);
        c.Gap(3);
        var f = ctx.Font.Bold;
        var bl2 = c.Y + c.Ascent(f, size + 0.5);
        c.Text(
            labelX,
            bl2,
            ctx.English ? "Total for the year" : "Summe für das laufende Jahr",
            f,
            size + 0.5,
            Tag.Label(FieldPaths.GrossTotal)
        );
        c.Text(
            c.Right,
            bl2,
            fmt.Money(t.GrossTotal),
            f,
            size + 0.5,
            Tag.Value(FieldPaths.GrossTotal),
            align: Align.Right
        );
        c.Y += Composer.LineHeight(size + 0.5);
    }

    public static void LegalNotice(Composer c, RenderContext ctx, double size)
    {
        c.Gap(10);
        c.Line("Rechtsbehelfsbelehrung", ctx.Font.Bold, size);
        c.Paragraph(
            [
                new(
                    "Gegen diesen Bescheid kann innerhalb eines Monats nach Bekanntgabe Widerspruch bzw. Einspruch eingelegt werden. Dieses Schreiben ist ein synthetisches Muster ohne Rechtswirkung."
                ),
            ],
            ctx.Font,
            size - 0.5,
            color: "#444444"
        );
    }
}

/// <summary>An official notice with header, file number and legal notice.</summary>
public sealed class AdminNotice : ILayoutFamily
{
    public string Name => "admin_notice";

    public DocumentClass Class => DocumentClass.Administrative;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 70, 44, 56, 60);
        var size = 10.0;
        c.Line(ctx.Spec.Issuer.Name, f.Bold, 11, Tag.Value(FieldPaths.IssuerName));
        c.Line(
            Parts.AddressLine1(ctx.Spec.Issuer.Address)
                + ", "
                + Parts.AddressLine2(ctx.Spec.Issuer.Address),
            f,
            8,
            null,
            color: "#444444"
        );
        Parts.AddressWindow(c, ctx, c.Left, 128, size);
        c.Y = 128;
        c.KeyValues(AdminParts.Meta(ctx), f, size - 1, c.Right - 200, valueRight: c.Right);
        c.Y = Math.Max(c.Y, 220) + 14;
        c.Line(AdminParts.Title(ctx), f.Bold, 12);
        c.Gap(8);
        c.Paragraph(AdminParts.Body(ctx), f, size);
        c.Gap(10);
        AdminParts.Summary(c, ctx, size - 0.5, c.Left);
        AdminParts.LegalNotice(c, ctx, size - 1);
        Parts.PageNumbers(c, ctx);
        return c.Build();
    }
}

/// <summary>A contribution notice in a boxed, form-like layout.</summary>
public sealed class AdminContribution : ILayoutFamily
{
    public string Name => "admin_contribution";

    public DocumentClass Class => DocumentClass.Administrative;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 50, 40, 50, 50);
        var size = 9.0;
        c.Rect(c.Left, c.Y, c.Width, 40, ctx.Accent);
        c.Text(
            c.Left + 10,
            c.Y + 17,
            ctx.Spec.Issuer.Name,
            f.Bold,
            11,
            Tag.Value(FieldPaths.IssuerName),
            "#ffffff"
        );
        c.Text(c.Left + 10, c.Y + 32, AdminParts.Title(ctx), f, 9, null, "#ffffff");
        c.Y += 52;
        var top = c.Y;
        Parts.RecipientLines(c, ctx, c.Left, size);
        var lb = c.Y;
        c.Y = top;
        c.KeyValues(AdminParts.Meta(ctx), f, size, c.Right - 210, valueRight: c.Right);
        c.Y = Math.Max(lb, c.Y) + 16;
        var boxTop = c.Y;
        c.Paragraph(AdminParts.Body(ctx), f, size, c.Left + 8, c.Width - 16);
        c.Gap(6);
        AdminParts.Summary(c, ctx, size, c.Left + 8);
        c.Rect(c.Left, boxTop - 6, c.Width, c.Y - boxTop + 10, null, "#888888", 0.6);
        AdminParts.LegalNotice(c, ctx, size - 0.5);
        return c.Build();
    }
}

/// <summary>A plain administrative letter.</summary>
public sealed class AdminLetter : ILayoutFamily
{
    public string Name => "admin_letter";

    public DocumentClass Class => DocumentClass.Administrative;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 72, 56, 72, 60);
        var size = 10.5;
        Parts.IssuerBlock(c, ctx, c.Right, 8.5, Align.Right, nameBold: false);
        c.Gap(20);
        Parts.RecipientLines(c, ctx, c.Left, size);
        c.Gap(20);
        c.KeyValues(AdminParts.Meta(ctx), f, size - 1, c.Left, valueX: c.Left + 120);
        c.Gap(14);
        c.Line(AdminParts.Title(ctx), f.Bold, size + 1);
        c.Gap(6);
        c.Line("Sehr geehrte Damen und Herren,", f, size);
        c.Gap(4);
        c.Paragraph(AdminParts.Body(ctx), f, size);
        c.Gap(8);
        AdminParts.Summary(c, ctx, size - 1, c.Left);
        c.Gap(10);
        c.Line("Mit freundlichen Grüßen", f, size);
        c.Line("Im Auftrag", f, size);
        return c.Build();
    }
}

// ---- Unknown / out of scope --------------------------------------------------------------

/// <summary>A concert flyer.</summary>
public sealed class UnknownFlyer : ILayoutFamily
{
    public string Name => "unknown_flyer";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, r.Chance(0.5) ? PageSize.A5 : PageSize.A4, 40, 40, 40, 40);
        c.Rect(0, 0, c.Size.Width, c.Size.Height * 0.45, ctx.Accent);
        c.Y = c.Size.Height * 0.12;
        c.Line(
            r.Pick(["LIVE", "KONZERT", "OPEN AIR", "JAZZ NIGHT"]),
            f.Bold,
            30,
            Tag.Header,
            color: "#ffffff",
            align: Align.Center
        );
        c.Line(ctx.Spec.Recipient.Name, f, 18, null, color: "#ffffff", align: Align.Center);
        c.Line(ctx.Spec.MusicianProfile, f, 12, null, color: "#ffffff", align: Align.Center);
        c.Y = (c.Size.Height * 0.45) + 24;
        c.Line(
            ctx.Fmt.Date(ctx.Spec.DocumentDate)
                + $" · {r.Between(18, 21)}:{r.Pick(["00", "30"])} Uhr",
            f.Bold,
            14,
            null,
            align: Align.Center
        );
        c.Line(
            $"{ctx.Spec.Subject} {ctx.Spec.Issuer.Address.City}",
            f,
            12,
            null,
            align: Align.Center
        );
        c.Gap(12);
        c.Paragraph(
            [
                new(
                    r.Pick([
                        "Ein Abend voller Musik, Improvisation und neuer Stücke. Eintritt frei, Spenden erbeten.",
                        "Mit Werken von Bach bis heute. Karten an der Abendkasse.",
                        "Release-Konzert des neuen Albums. Einlass eine Stunde vor Beginn.",
                    ])
                ),
            ],
            f,
            11,
            align: Align.Center
        );
        c.Gap(10);
        c.Line(
            $"Eintritt {r.Between(8, 25)} € / ermäßigt {r.Between(5, 12)} €",
            f,
            11,
            null,
            align: Align.Center
        );
        return c.Build();
    }
}

/// <summary>A hand-written-looking set list.</summary>
public sealed class UnknownSetlist : ILayoutFamily
{
    public string Name => "unknown_setlist";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = r.Chance(0.5)
            ? new FontRef("dejavu_serif", FontStyle.Italic)
            : new FontRef(r.Pick(FontFamilies.All));
        var c = new Composer(ctx.Fonts, PageSize.A4, 70, 60, 70, 60);
        c.Line("Setlist – " + ctx.Spec.Subject, f, 22);
        c.Line(ctx.Fmt.Date(ctx.Spec.DocumentDate), f, 12, null, color: "#555555");
        c.Gap(16);
        var songs = r.Sample(Pools.WorkTitles, r.Between(8, 16));
        for (var i = 0; i < songs.Count; i++)
        {
            c.Line(
                $"{i + 1}. {songs[i]}"
                    + (r.Chance(0.2) ? $" ({r.Between(2, 7)}:{r.Between(10, 59):00})" : ""),
                f,
                16,
                null,
                lineHeight: 26
            );
            if (i == songs.Count / 2)
            {
                c.Line("— Pause —", f, 13, null, color: "#777777", lineHeight: 26);
            }
        }

        return c.Build();
    }
}

/// <summary>A recipe card.</summary>
public sealed class UnknownRecipe : ILayoutFamily
{
    public string Name => "unknown_recipe";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A5, 40, 40, 40, 40);
        var dish = r.Pick([
            "Linsensuppe",
            "Apfelkuchen",
            "Kartoffelsalat",
            "Gemüselasagne",
            "Pfannkuchen",
        ]);
        c.Line(dish, f.Bold, 18, Tag.Header, color: ctx.Accent);
        c.Line(
            $"Für {r.Between(2, 6)} Personen · {r.Between(20, 90)} Minuten",
            f,
            9,
            null,
            color: "#666666"
        );
        c.Gap(10);
        c.Line("Zutaten", f.Bold, 11);
        foreach (
            var z in r.Sample(
                [
                    "250 g Mehl",
                    "3 Eier",
                    "500 ml Milch",
                    "1 Prise Salz",
                    "2 EL Öl",
                    "1 Zwiebel",
                    "400 g Kartoffeln",
                    "200 g Linsen",
                    "1 TL Zucker",
                    "4 Äpfel",
                ],
                r.Between(4, 8)
            )
        )
        {
            c.Line("• " + z, f, 9.5);
        }

        c.Gap(8);
        c.Line("Zubereitung", f.Bold, 11);
        c.Paragraph(
            [
                new(
                    "Alle Zutaten vorbereiten und in einer großen Schüssel gut verrühren. Im vorgeheizten Ofen bzw. im Topf garen, bis alles weich ist. Mit Salz und Pfeffer abschmecken und warm servieren."
                ),
            ],
            f,
            9.5
        );
        return c.Build();
    }
}

/// <summary>A two-column club newsletter.</summary>
public sealed class UnknownNewsletter : ILayoutFamily
{
    public string Name => "unknown_newsletter";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 46, 40, 46, 46);
        c.Rect(c.Left, c.Y, c.Width, 44, ctx.Accent);
        c.Text(
            c.Left + 12,
            c.Y + 30,
            r.Pick(["Vereinsnachrichten", "Newsletter", "Mitgliederbrief", "Chorblatt"]),
            f.Bold,
            22,
            Tag.Header,
            "#ffffff"
        );
        c.Y += 56;
        c.Line($"Ausgabe {r.Between(1, 12)}/{ctx.Spec.TaxYear}", f, 9, null, color: "#666666");
        c.Gap(8);
        var colW = (c.Width - 20) / 2;
        var top = c.Y;
        string[] heads =
        [
            "Rückblick auf das Sommerfest",
            "Neue Probenzeiten",
            "Wir gratulieren",
            "Termine im Herbst",
            "Aus dem Vorstand",
        ];
        var picked = r.Sample(heads, 4);
        for (var i = 0; i < picked.Count; i++)
        {
            var x = i < 2 ? c.Left : c.Left + colW + 20;
            if (i == 2)
            {
                c.Y = top;
            }

            c.Paragraph([new(picked[i])], f.Bold, 12, x, colW);
            c.Paragraph(
                [
                    new(
                        "Liebe Mitglieder, wir freuen uns über die rege Beteiligung der letzten Wochen. Die nächsten Proben finden wie gewohnt statt; Gäste sind herzlich willkommen. Bitte denkt an die Anmeldung zur Chorfahrt und an die Beiträge für das kommende Halbjahr."
                    ),
                ],
                f,
                9,
                x,
                colW
            );
            c.Gap(10);
        }

        return c.Build();
    }
}

/// <summary>A private letter.</summary>
public sealed class UnknownPrivateLetter : ILayoutFamily
{
    public string Name => "unknown_private_letter";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = r.Chance(0.5) ? new FontRef("dejavu_serif", FontStyle.Italic) : ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 72, 60, 72, 60);
        var size = 11.5;
        c.Line(
            ctx.Spec.Issuer.Address.City + ", " + ctx.Fmt.Date(ctx.Spec.DocumentDate),
            f,
            size,
            null,
            align: Align.Right
        );
        c.Gap(20);
        c.Line($"Liebe/r {ctx.Spec.Recipient.Name.Split(' ')[0]},", f, size);
        c.Gap(8);
        foreach (
            var p in r.Sample(
                [
                    "vielen Dank für Deinen Brief und die schönen Fotos vom Konzert. Wir haben uns sehr gefreut, von Dir zu hören.",
                    "Bei uns ist alles in Ordnung. Der Garten blüht, und die Kinder üben fleißig Klavier, auch wenn es manchmal schief klingt.",
                    "Wann kommst Du uns wieder besuchen? Im Sommer wäre es schön, dann können wir zusammen an den See fahren.",
                    "Ich lege Dir das Rezept für den Kuchen bei, nach dem Du gefragt hast.",
                    "Grüß bitte alle von uns und pass gut auf Dich auf.",
                ],
                r.Between(3, 5)
            )
        )
        {
            c.Paragraph([new(p)], f, size);
            c.Gap(6);
        }

        c.Gap(10);
        c.Line("Herzliche Grüße", f, size);
        c.Line(ctx.Spec.Issuer.Name.Split(' ')[0], f, size + 2);
        return c.Build();
    }
}

// ---- Unknown kinds for tuning only (generator 2.3, D41) ----------------------------------
// These kinds appear only in the unknown-only worlds of the calibration split, never in
// test_unknown, so the out-of-scope rule can be chosen without the test unknowns. Some
// print amounts on purpose (a menu, ticket prices, instrument values).

/// <summary>A concert programme: works, composers, performers, sometimes ticket prices.</summary>
public sealed class UnknownProgram : ILayoutFamily
{
    public string Name => "unknown_program";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, r.Chance(0.6) ? PageSize.A5 : PageSize.A4, 46, 44, 46, 44);
        c.Line(
            r.Pick(["Programm", "Konzertprogramm", "Programmfolge", "Abendprogramm"]),
            f.Bold,
            20,
            Tag.Header,
            color: ctx.Accent,
            align: Align.Center
        );
        c.Line(
            $"{ctx.Spec.Subject} · {ctx.Fmt.Date(ctx.Spec.DocumentDate)} · {r.Between(18, 20)}:{r.Pick(["00", "30"])} Uhr",
            f,
            10,
            null,
            color: "#555555",
            align: Align.Center
        );
        c.Gap(14);
        var works = r.Sample(Pools.WorkTitles, r.Between(5, 9));
        for (var i = 0; i < works.Count; i++)
        {
            var composer = $"{r.Pick(Pools.FirstNames)} {r.Pick(Pools.LastNames)}";
            c.Line(works[i], f.Bold, 11.5);
            c.Line(
                $"{composer} ({r.Between(1685, 1990)}){(r.Chance(0.4) ? $" – ca. {r.Between(4, 25)} Min." : "")}",
                f,
                9.5,
                null,
                color: "#444444"
            );
            c.Gap(5);
            if (i == works.Count / 2)
            {
                c.Line("– Pause –", f, 10, null, color: "#777777", align: Align.Center);
                c.Gap(5);
            }
        }

        c.Gap(8);
        c.Line("Es spielen", f.Bold, 10);
        c.Line(
            $"{ctx.Spec.Recipient.Name}, {r.Pick(Pools.Instruments)} · {r.Pick(Pools.FirstNames)} {r.Pick(Pools.LastNames)}, {r.Pick(Pools.Instruments)}",
            f,
            9.5
        );
        if (r.Chance(0.5))
        {
            c.Gap(10);
            var full = r.Between(12, 30);
            c.Line(
                $"Eintritt {ctx.Fmt.Number(full, 2)} € · ermäßigt {ctx.Fmt.Number(full / 2m, 2)} €",
                f,
                9.5,
                null,
                color: "#444444",
                align: Align.Center
            );
        }

        return c.Build();
    }
}

/// <summary>A rehearsal plan: dates, times, rooms and pieces in a table.</summary>
public sealed class UnknownRehearsalPlan : ILayoutFamily
{
    public string Name => "unknown_rehearsal_plan";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 50, 50, 50, 50);
        c.Line(
            r.Pick(["Probenplan", "Probenplan Herbst", "Termine und Proben", "Probenübersicht"]),
            f.Bold,
            18,
            Tag.Header
        );
        c.Line(
            $"{r.Pick(["Ensemble", "Band", "Projektorchester", "Kammerchor"])} {r.Pick(Pools.WorkTitles)}",
            f,
            11,
            null,
            color: "#555555"
        );
        c.Gap(12);
        var start = ctx.Spec.DocumentDate;
        var rows = new List<Cell[]>();
        var n = r.Between(6, 14);
        for (var i = 0; i < n; i++)
        {
            var day = start.AddDays(i * r.Between(3, 8));
            var from = r.Between(10, 19);
            rows.Add([
                new Cell(ctx.Fmt.Date(day)),
                new Cell($"{from}:00–{from + r.Between(2, 4)}:00"),
                new Cell(
                    r.Pick([ctx.Spec.Subject ?? "Proberaum", "Probenraum", "Gemeindesaal", "Aula"])
                ),
                new Cell(r.Pick(Pools.WorkTitles)),
            ]);
        }

        c.Table(
            [
                new Column("Datum", 90),
                new Column("Zeit", 90),
                new Column("Ort", 150),
                new Column("Stücke", c.Width - 330, Wrap: true),
            ],
            rows,
            new TableStyle
            {
                Font = f,
                Size = 10,
                HeaderFill = "#e8e8e8",
                RuleColor = "#bbbbbb",
            }
        );
        c.Gap(12);
        c.Paragraph(
            [
                new(
                    r.Pick([
                        "Bitte pünktlich sein und die Noten mitbringen. Absagen bitte rechtzeitig per Nachricht.",
                        "Generalprobe mit allen Beteiligten. Einspielen eine halbe Stunde vorher.",
                        "Änderungen werden in der Gruppe bekanntgegeben.",
                    ])
                ),
            ],
            f,
            10
        );
        return c.Build();
    }
}

/// <summary>A technical rider: channel list and stage requirements.</summary>
public sealed class UnknownTechRider : ILayoutFamily
{
    public string Name => "unknown_tech_rider";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 50, 50, 50, 50);
        c.Line(
            r.Pick(["Technical Rider", "Technik-Rider", "Bühnenanweisung", "Stage Rider"]),
            f.Bold,
            18,
            Tag.Header
        );
        c.Line(ctx.Spec.Recipient.Name, f, 12, null, color: "#555555");
        c.Gap(12);
        var mics = new[] { "SM58", "SM57", "Beta 52", "e604", "KM184", "DI-Box", "MD421", "C414" };
        var rows = new List<Cell[]>();
        var n = r.Between(6, 16);
        for (var i = 0; i < n; i++)
        {
            rows.Add([
                new Cell((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Cell(r.Pick(Pools.Instruments)),
                new Cell(r.Pick(mics)),
                new Cell(r.Pick(["Stativ kurz", "Stativ groß", "Clip", "–", "Phantomspeisung"])),
            ]);
        }

        c.Table(
            [
                new Column("Kanal", 50, Align.Right),
                new Column("Instrument", 150),
                new Column("Mikrofon", 120),
                new Column("Hinweis", c.Width - 320),
            ],
            rows,
            new TableStyle
            {
                Font = f,
                Size = 10,
                Grid = r.Chance(0.5),
                HeaderFill = "#dddddd",
            }
        );
        c.Gap(12);
        c.Line("Bühne", f.Bold, 11);
        foreach (
            var line in r.Sample(
                [
                    $"Bühnenfläche mindestens {r.Between(4, 8)} × {r.Between(3, 6)} m",
                    $"{r.Between(2, 6)} Monitorwege",
                    "Stromanschluss 230 V an der Bühnenkante",
                    "Aufbau und Soundcheck zwei Stunden vor Einlass",
                    "Getränke und ein ruhiger Raum für die Musiker",
                ],
                r.Between(3, 5)
            )
        )
        {
            c.Line("• " + line, f, 10);
        }

        return c.Build();
    }
}

/// <summary>A café menu: dishes and drinks with prices.</summary>
public sealed class UnknownMenu : ILayoutFamily
{
    public string Name => "unknown_menu";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, r.Chance(0.5) ? PageSize.A5 : PageSize.A4, 44, 44, 44, 44);
        c.Line(
            r.Pick(["Speisekarte", "Karte", "Getränkekarte", "Tageskarte"]),
            f.Bold,
            20,
            Tag.Header,
            color: ctx.Accent,
            align: Align.Center
        );
        c.Line($"{ctx.Spec.Subject}", f, 11, null, color: "#555555", align: Align.Center);
        c.Gap(12);
        (string Head, string[] Items)[] sections =
        [
            (
                "Getränke",
                [
                    "Kaffee",
                    "Cappuccino",
                    "Tee",
                    "Apfelschorle",
                    "Mineralwasser",
                    "Pils 0,3 l",
                    "Weinschorle",
                ]
            ),
            (
                "Speisen",
                [
                    "Tagessuppe",
                    "Flammkuchen",
                    "Brezel",
                    "Käsebrot",
                    "Salat der Saison",
                    "Kartoffelsuppe",
                ]
            ),
            (
                "Kuchen",
                ["Apfelkuchen", "Käsekuchen", "Schokoladenkuchen", "Waffel mit Puderzucker"]
            ),
        ];
        foreach (var (head, items) in sections)
        {
            c.Line(head, f.Bold, 12);
            foreach (var item in r.Sample(items, r.Between(2, items.Length)))
            {
                var price = r.Between(150, 1290) / 10 * 10 / 100m;
                var y = c.Y + c.Ascent(f, 10);
                c.Text(c.Left, y, item, f, 10);
                c.Text(
                    c.Right,
                    y,
                    ctx.Fmt.Number(price, 2) + (r.Chance(0.5) ? " €" : ""),
                    f,
                    10,
                    align: Align.Right
                );
                c.Gap(Composer.LineHeight(10));
            }

            c.Gap(8);
        }

        c.Line("Alle Preise inkl. Bedienung.", f, 8.5, null, color: "#777777", align: Align.Center);
        return c.Build();
    }
}

/// <summary>A private instrument inventory or packing list, sometimes with values.</summary>
public sealed class UnknownGearList : ILayoutFamily
{
    public string Name => "unknown_gear_list";

    public DocumentClass Class => DocumentClass.Unknown;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 56, 50, 56, 50);
        c.Line(
            r.Pick(["Packliste", "Inventarliste", "Equipment", "Instrumente und Zubehör"]),
            f.Bold,
            18,
            Tag.Header
        );
        c.Line(
            $"{ctx.Spec.Recipient.Name} · Stand {ctx.Fmt.Date(ctx.Spec.DocumentDate)}",
            f,
            10,
            null,
            color: "#555555"
        );
        c.Gap(12);
        var values = r.Chance(0.5);
        var extras = new[]
        {
            "Notenständer",
            "Kabel 6 m",
            "Stimmgerät",
            "Koffer",
            "Gigbag",
            "Ersatzsaiten",
            "Pedal",
            "Stativ",
        };
        var rows = new List<Cell[]>();
        var n = r.Between(5, 12);
        for (var i = 0; i < n; i++)
        {
            var item = i < 2 ? r.Pick(Pools.Instruments) : r.Pick(extras);
            var cells = new List<Cell>
            {
                new(item),
                new(r.Chance(0.5) ? "SN " + r.Digits(6) : "–"),
                new(r.Pick(["ja", "ja", "nein", "–"])),
            };
            if (values)
            {
                var v = i < 2 ? r.Between(300, 6000) : r.Between(10, 250);
                cells.Add(new(ctx.Fmt.Number(v, 2)));
            }

            rows.Add([.. cells]);
        }

        var columns = new List<Column>
        {
            new("Gegenstand", 180),
            new("Seriennummer", 120),
            new("Eingepackt", 80),
        };
        if (values)
        {
            columns.Add(new Column("Wert €", c.Width - 380, Align.Right));
        }

        c.Table(
            columns,
            rows,
            new TableStyle
            {
                Font = f,
                Size = 10,
                RuleColor = "#bbbbbb",
            }
        );
        return c.Build();
    }
}

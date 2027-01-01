using MusicianTax.Schema;

namespace MusicianTax.Rendering.Families;

/// <summary>Shared pieces of the statement families.</summary>
internal static class StatementParts
{
    public static List<(string Label, string Value, string Field)> HeaderRows(RenderContext ctx)
    {
        var s = ctx.Spec;
        var fmt = ctx.Fmt;
        return
        [
            (ctx.L("statement_number"), s.DocumentNumber ?? "", FieldPaths.DocumentNumber),
            (ctx.L("date"), fmt.Date(s.DocumentDate), FieldPaths.DocumentDate),
            (ctx.L("period"), fmt.Date(s.PeriodStart!.Value), FieldPaths.ServiceStart),
            ("–", fmt.Date(s.PeriodEnd!.Value), FieldPaths.ServiceEnd),
            (ctx.L("account"), fmt.Iban(s.AccountIban!), FieldPaths.AccountIban),
        ];
    }

    public static void Balance(
        Composer c,
        RenderContext ctx,
        string labelKey,
        Money amount,
        string field,
        double size,
        double labelX,
        double right,
        bool bold
    )
    {
        var f = bold ? ctx.Font.Bold : ctx.Font;
        var bl = c.Y + c.Ascent(f, size);
        c.EnsureSpace(Composer.LineHeight(size));
        c.Text(labelX, bl, ctx.L(labelKey), f, size, Tag.Label(field));
        c.Text(right, bl, ctx.Fmt.Money(amount), f, size, Tag.Value(field), align: Align.Right);
        c.Y += Composer.LineHeight(size);
    }
}

/// <summary>A classic list statement: header block, table with reference column, balances.</summary>
public sealed class StatementList : ILayoutFamily
{
    public string Name => "statement_list";

    public DocumentClass Class => DocumentClass.BankStatement;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 46, 40, 46, 50);
        var size = r.Pick([8.0, 8.5]);
        c.Line(
            ctx.Spec.Issuer.Name,
            f.Bold,
            14,
            Tag.Value(FieldPaths.IssuerName),
            color: ctx.Accent
        );
        c.Line(
            ctx.English
                ? "Account statement"
                : r.Pick(["Kontoauszug", "Kontoauszug Geschäftskonto", "Umsatzübersicht"]),
            f,
            11
        );
        c.Gap(10);
        var top = c.Y;
        Parts.RecipientLines(c, ctx, c.Left, size + 1);
        var lb = c.Y;
        c.Y = top;
        c.KeyValues(StatementParts.HeaderRows(ctx), f, size, c.Right - 220, valueRight: c.Right);
        c.Y = Math.Max(lb, c.Y) + 14;
        StatementParts.Balance(
            c,
            ctx,
            "opening_balance",
            ctx.Spec.OpeningBalance!.Value,
            FieldPaths.OpeningBalance,
            size + 0.5,
            c.Left,
            c.Right,
            false
        );
        c.Gap(4);
        var (cols, rows) = Parts.StatementTable(ctx, c.Width);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                HeaderFill = "#e8e8e8",
                RuleColor = "#cccccc",
            },
            carry: new CarryOver(ctx.L("carry_over"), cols.Count - 1, Parts.RunningBalance(ctx))
        );
        c.Gap(6);
        StatementParts.Balance(
            c,
            ctx,
            "closing_balance",
            Parts.ClosingBalance(ctx.Spec),
            FieldPaths.ClosingBalance,
            size + 1,
            c.Left,
            c.Right,
            true
        );
        Parts.PageNumbers(c, ctx, 7, Align.Right);
        return c.Build();
    }
}

/// <summary>Boxed header with balances on top and a gridded table.</summary>
public sealed class StatementBoxed : ILayoutFamily
{
    public string Name => "statement_boxed";

    public DocumentClass Class => DocumentClass.BankStatement;

    public Layout Compose(RenderContext ctx)
    {
        var r = ctx.Rng;
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 40, 36, 40, 50);
        var size = r.Pick([7.5, 8.0]);
        c.Rect(c.Left, c.Y, c.Width, 26, ctx.Accent);
        c.Text(
            c.Left + 8,
            c.Y + 18,
            ctx.Spec.Issuer.Name,
            f.Bold,
            12,
            Tag.Value(FieldPaths.IssuerName),
            "#ffffff"
        );
        c.Text(
            c.Right - 8,
            c.Y + 18,
            ctx.L("statement_number"),
            f,
            10,
            null,
            "#ffffff",
            Align.Right
        );
        c.Y += 36;
        var boxTop = c.Y;
        c.KeyValues(
            StatementParts.HeaderRows(ctx),
            f,
            size + 0.5,
            c.Left + 8,
            valueX: c.Left + 110
        );
        var lb = c.Y;
        c.Y = boxTop;
        StatementParts.Balance(
            c,
            ctx,
            "opening_balance",
            ctx.Spec.OpeningBalance!.Value,
            FieldPaths.OpeningBalance,
            size + 0.5,
            c.Left + (c.Width / 2) + 10,
            c.Right - 8,
            false
        );
        StatementParts.Balance(
            c,
            ctx,
            "closing_balance",
            Parts.ClosingBalance(ctx.Spec),
            FieldPaths.ClosingBalance,
            size + 0.5,
            c.Left + (c.Width / 2) + 10,
            c.Right - 8,
            true
        );
        c.Y = Math.Max(lb, c.Y) + 4;
        c.Rect(c.Left, boxTop - 6, c.Width, c.Y - boxTop + 8, null, "#888888", 0.6);
        c.Gap(10);
        Parts.RecipientLines(c, ctx, c.Left, size + 0.5);
        c.Gap(10);
        var (cols, rows) = Parts.StatementTable(ctx, c.Width);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                Grid = true,
                RuleColor = "#999999",
                HeaderFill = "#f0f0f0",
                Padding = 2.5,
            },
            carry: new CarryOver(ctx.L("carry_over"), cols.Count - 1, Parts.RunningBalance(ctx))
        );
        Parts.PageNumbers(c, ctx, 7);
        return c.Build();
    }
}

/// <summary>A compact statement without reference column, in a small font.</summary>
public sealed class StatementCompact : ILayoutFamily
{
    public string Name => "statement_compact";

    public DocumentClass Class => DocumentClass.BankStatement;

    public Layout Compose(RenderContext ctx)
    {
        var f = ctx.Font;
        var c = new Composer(ctx.Fonts, PageSize.A4, 50, 34, 50, 44);
        var size = 7.5;
        var top = c.Y;
        c.Line(ctx.Spec.Issuer.Name, f.Bold, 11, Tag.Value(FieldPaths.IssuerName));
        Parts.RecipientLines(c, ctx, c.Left, size);
        var lb = c.Y;
        c.Y = top;
        c.KeyValues(StatementParts.HeaderRows(ctx), f, size, c.Right - 190, valueRight: c.Right);
        c.Y = Math.Max(lb, c.Y) + 8;
        c.Rule(c.Y, c.Left, c.Right, 0.8, "#000000");
        c.Gap(4);
        StatementParts.Balance(
            c,
            ctx,
            "opening_balance",
            ctx.Spec.OpeningBalance!.Value,
            FieldPaths.OpeningBalance,
            size,
            c.Left,
            c.Right,
            false
        );
        var (cols, rows) = Parts.StatementTable(ctx, c.Width, referenceColumn: false);
        c.Table(
            cols,
            rows,
            new TableStyle
            {
                Font = f,
                Size = size,
                RuleColor = null,
                HeaderBold = true,
                Padding = 1.5,
            },
            carry: new CarryOver(ctx.L("carry_over"), cols.Count - 1, Parts.RunningBalance(ctx))
        );
        c.Rule(c.Y + 1, c.Left, c.Right, 0.8, "#000000");
        c.Gap(4);
        StatementParts.Balance(
            c,
            ctx,
            "closing_balance",
            Parts.ClosingBalance(ctx.Spec),
            FieldPaths.ClosingBalance,
            size + 0.5,
            c.Left,
            c.Right,
            true
        );
        Parts.PageNumbers(c, ctx, 6.5, Align.Right);
        return c.Build();
    }
}

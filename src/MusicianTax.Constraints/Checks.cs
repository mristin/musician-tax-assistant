using System.Globalization;
using MusicianTax.Schema;

namespace MusicianTax.Constraints;

/// <summary>The values the checks read, in minor units of one currency.</summary>
public sealed record CheckValues
{
    /// <summary>Header amounts by field (net_total, vat_total, gross_total, opening_balance, closing_balance).</summary>
    public required IReadOnlyDictionary<string, long?> Money { get; init; }

    /// <summary>Header dates by field.</summary>
    public required IReadOnlyDictionary<string, DateOnly?> Dates { get; init; }

    public required IReadOnlyList<(
        decimal? Quantity,
        decimal? UnitPrice,
        long? Total
    )> Lines { get; init; }

    public required IReadOnlyList<(
        decimal? Rate,
        long? Net,
        long? Vat,
        long? Gross
    )> Groups { get; init; }

    public required IReadOnlyList<long?> Statement { get; init; }

    /// <summary>Minor units per major unit (100 for EUR).</summary>
    public required long MinorPerMajor { get; init; }

    /// <summary>Whether all present amounts share one currency.</summary>
    public required bool OneCurrency { get; init; }

    /// <summary>The ISO code of the amounts (EUR when there are none).</summary>
    public string CurrencyCode { get; init; } = "EUR";

    /// <summary>The printed VAT statement (<c>small_business_no_vat</c>, …), if read.</summary>
    public string? VatStatement { get; init; }
}

/// <summary>The checks of DESIGN.md §7.6.1.</summary>
public static class Checks
{
    public static readonly IReadOnlyList<string> MoneyFields =
    [
        "net_total",
        "vat_total",
        "gross_total",
        "opening_balance",
        "closing_balance",
    ];

    public static readonly IReadOnlyList<string> DateFields =
    [
        "document_date",
        "due_date",
        "service_period_start",
        "service_period_end",
    ];

    /// <summary>Reads the values of some fields.</summary>
    public static CheckValues ValuesOf(DocumentFields f)
    {
        var amounts = new List<Money>();
        long? M(FieldValue<Money> v)
        {
            if (v is FieldValue<Money>.Present p)
            {
                amounts.Add(p.Value);
                return p.Value.Minor;
            }

            return null;
        }

        static DateOnly? D(FieldValue<DateOnly> v) =>
            v is FieldValue<DateOnly>.Present p ? p.Value : null;
        static decimal? N(FieldValue<decimal> v) =>
            v is FieldValue<decimal>.Present p ? p.Value : null;
        var money = new Dictionary<string, long?>(StringComparer.Ordinal)
        {
            ["net_total"] = M(f.NetTotal),
            ["vat_total"] = M(f.VatTotal),
            ["gross_total"] = M(f.GrossTotal),
            ["opening_balance"] = M(f.OpeningBalance),
            ["closing_balance"] = M(f.ClosingBalance),
        };
        var lines = f
            .LineItems.Select(l => (N(l.Quantity), N(l.UnitPrice), M(l.LineTotal)))
            .ToList();
        var groups = f
            .VatBreakdown.Select(g => (N(g.Rate), M(g.Net), M(g.Vat), M(g.Gross)))
            .ToList();
        var statement = f.StatementLines.Select(s => M(s.Amount)).ToList();
        var currencies = amounts
            .Select(a => a.Currency.Code)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return new CheckValues
        {
            Money = money,
            Dates = new Dictionary<string, DateOnly?>(StringComparer.Ordinal)
            {
                ["document_date"] = D(f.DocumentDate),
                ["due_date"] = D(f.DueDate),
                ["service_period_start"] = D(f.ServicePeriodStart),
                ["service_period_end"] = D(f.ServicePeriodEnd),
            },
            Lines = lines,
            Groups = groups,
            Statement = statement,
            MinorPerMajor = amounts.Count > 0 ? amounts[0].Currency.MinorPerMajor : 100,
            OneCurrency = currencies.Count <= 1,
            CurrencyCode = currencies.Count > 0 ? currencies[0] : "EUR",
            VatStatement = f.PrintedVatTreatment is FieldValue<string>.Present st ? st.Value : null,
        };
    }

    /// <summary>Printed statements that say no VAT is charged.</summary>
    public static readonly IReadOnlySet<string> NoVatStatements = new HashSet<string>(
        StringComparer.Ordinal
    )
    {
        "small_business_no_vat",
        "exempt_teaching",
        "exempt_cultural",
        "exempt_rent",
        "reverse_charge",
    };

    public static List<CheckResult> Run(CheckValues v)
    {
        var results = new List<CheckResult>();
        var net = v.Money["net_total"];
        var vat = v.Money["vat_total"];
        var gross = v.Money["gross_total"];
        string I(long x) => x.ToString(CultureInfo.InvariantCulture);
        void Add(string name, string[] fields, bool? ok, string detail) =>
            results.Add(
                new CheckResult(
                    name,
                    ok is null ? CheckStatus.NotCheckable
                        : ok.Value ? CheckStatus.Satisfied
                        : CheckStatus.Violated,
                    fields,
                    ok is null ? "" : detail
                )
            );

        if (!v.OneCurrency)
        {
            Add("currency", [], false, "amounts in more than one currency");
            return results;
        }

        Add(
            "net_vat_gross",
            ["net_total", "vat_total", "gross_total"],
            net is { } n && vat is { } t && gross is { } g ? n + t == g : null,
            net is { } n2 && vat is { } t2 && gross is { } g2
                ? $"{I(n2)} + {I(t2)} = {I(n2 + t2)} vs {I(g2)}"
                : ""
        );

        // Lines: every line needs a total; the sum matches net or gross.
        if (
            v.Lines.Count > 0
            && v.Lines.All(l => l.Total is not null)
            && (net is not null || gross is not null)
        )
        {
            var sum = v.Lines.Sum(l => l.Total!.Value);
            var tol = (v.Lines.Count + 1) / 2;
            // A discount on the whole document is printed outside the line table and is not a
            // field, so a total up to half below the line sum is accepted; a total above it is not.
            bool Fits(long total) =>
                Math.Abs(sum - total) <= tol
                || (
                    Math.Sign(total) == Math.Sign(sum)
                    && Math.Abs(total) < Math.Abs(sum)
                    && Math.Abs(total) * 2 >= Math.Abs(sum)
                );
            var ok = (net is { } nn && Fits(nn)) || (gross is { } gg && Fits(gg));
            Add(
                "lines_sum",
                ["line_items[].line_total", "net_total", "gross_total"],
                ok,
                $"Σ lines {I(sum)} vs net {(net is { } a ? I(a) : "–")} / gross {(gross is { } b ? I(b) : "–")} (±{I(tol)})"
            );
        }
        else
        {
            Add("lines_sum", ["line_items[].line_total", "net_total", "gross_total"], null, "");
        }

        var products = v
            .Lines.Where(l => l is { Quantity: not null, UnitPrice: not null, Total: not null })
            .ToList();
        if (products.Count > 0)
        {
            var bad = products
                .Select(l =>
                    (
                        Product: l.Quantity!.Value * l.UnitPrice!.Value * v.MinorPerMajor,
                        l.Total!.Value
                    )
                )
                // A line discount lowers the total below quantity × unit price; a total above
                // it, or of the other sign, is a conflict.
                .Where(p =>
                    Math.Abs(p.Product - p.Value) > 1m
                    && (
                        Math.Sign(p.Product) != Math.Sign(p.Value)
                        || Math.Abs(p.Value) > Math.Abs(p.Product)
                    )
                )
                .ToList();
            Add(
                "line_product",
                ["line_items[].quantity", "line_items[].unit_price", "line_items[].line_total"],
                bad.Count == 0,
                bad.Count == 0
                    ? $"{products.Count} lines"
                    : $"{bad.Count} of {products.Count} lines differ, e.g. {bad[0].Product.ToString("0.##", CultureInfo.InvariantCulture)} vs {I(bad[0].Value)}"
            );
        }
        else
        {
            Add("line_product", ["line_items[]"], null, "");
        }

        // German VAT rates (euro amounts only): the VAT must be 7 % or 19 % of the net, or
        // the included VAT of the gross (gross pricing); with several VAT groups it must lie
        // between the two. Other currencies follow other rates and are not checked.
        if (
            vat is { } vr
            && vr != 0
            && v.CurrencyCode == "EUR"
            && (net is not null || gross is not null)
        )
        {
            var several = v.Groups.Count > 1;
            // Per-line rounding adds up to half a minor unit per line.
            var tol = 1m + (0.5m * Math.Max(v.Lines.Count, v.Groups.Count));
            bool Near(decimal x) => Math.Abs(x - vr) <= tol;
            bool Between(decimal lo, decimal hi) => vr >= lo - tol && vr <= hi + tol;
            bool ok;
            string detail;
            if (net is { } nr)
            {
                // Several groups: one may be zero-rated, so only the upper bound holds.
                ok = several ? Between(0, nr * 0.19m) : Near(nr * 0.07m) || Near(nr * 0.19m);
                detail = $"VAT {I(vr)} on net {I(nr)}";
            }
            else
            {
                var gr = gross!.Value;
                var lo = gr * 0.07m / 1.07m;
                var hi = gr * 0.19m / 1.19m;
                ok = several ? Between(0, hi) : Near(lo) || Near(hi);
                detail = $"included VAT {I(vr)} in gross {I(gr)}";
            }

            Add("vat_rate", ["vat_total", "net_total", "gross_total"], ok, detail);
        }
        else
        {
            Add("vat_rate", ["vat_total", "net_total", "gross_total"], null, "");
        }

        // A VAT amount next to a statement that no VAT is charged: a small business that
        // shows VAT owes it (§ 14c UStG), and an exempt or reverse-charge invoice must not
        // show it. Either way the document needs review.
        var anyVat = (vat is { } va && va != 0) || v.Groups.Any(g => g.Vat is { } gv && gv != 0);
        Add(
            "vat_statement",
            ["printed_vat_treatment", "vat_total"],
            v.VatStatement is { } statement && NoVatStatements.Contains(statement) ? !anyVat : null,
            $"{v.VatStatement} with VAT {(vat is { } shown ? I(shown) : "in the breakdown")}"
        );

        var groupVat = v.Groups.Where(g => g.Vat is not null).ToList();
        if (groupVat.Count > 0 && groupVat.Count == v.Groups.Count && vat is { } vt)
        {
            var sum = groupVat.Sum(g => g.Vat!.Value);
            Add(
                "vat_groups_sum",
                ["vat_breakdown[].vat", "vat_total"],
                Math.Abs(sum - vt) <= groupVat.Count - 1,
                $"Σ group VAT {I(sum)} vs {I(vt)}"
            );
        }
        else
        {
            Add("vat_groups_sum", ["vat_breakdown[].vat", "vat_total"], null, "");
        }

        var rated = v
            .Groups.Where(g => g is { Rate: not null, Net: not null, Vat: not null })
            .ToList();
        if (rated.Count > 0)
        {
            var bad = rated
                .Where(g => Math.Abs(g.Net!.Value * g.Rate!.Value - g.Vat!.Value) > 1m)
                .ToList();
            Add(
                "group_rate",
                ["vat_breakdown[]"],
                bad.Count == 0,
                $"{bad.Count} of {rated.Count} groups differ"
            );
        }
        else
        {
            Add("group_rate", ["vat_breakdown[]"], null, "");
        }

        var complete = v
            .Groups.Where(g => g is { Net: not null, Vat: not null, Gross: not null })
            .ToList();
        if (complete.Count > 0)
        {
            var bad = complete.Count(g => g.Net!.Value + g.Vat!.Value != g.Gross!.Value);
            Add(
                "group_sum",
                ["vat_breakdown[]"],
                bad == 0,
                $"{bad} of {complete.Count} groups: net + VAT ≠ gross"
            );
        }
        else
        {
            Add("group_sum", ["vat_breakdown[]"], null, "");
        }

        var opening = v.Money["opening_balance"];
        var closing = v.Money["closing_balance"];
        if (
            opening is { } o
            && closing is { } c
            && v.Statement.Count > 0
            && v.Statement.All(a => a is not null)
        )
        {
            var sum = v.Statement.Sum(a => a!.Value);
            Add(
                "statement_balance",
                ["opening_balance", "statement_lines[].amount", "closing_balance"],
                o + sum == c,
                $"{I(o)} + {I(sum)} = {I(o + sum)} vs {I(c)}"
            );
        }
        else
        {
            Add(
                "statement_balance",
                ["opening_balance", "statement_lines[].amount", "closing_balance"],
                null,
                ""
            );
        }

        var s = v.Dates["service_period_start"];
        var e = v.Dates["service_period_end"];
        var d = v.Dates["document_date"];
        var due = v.Dates["due_date"];
        bool? order = null;
        if (s is not null && e is not null)
        {
            order = s <= e;
        }

        if (d is not null && due is not null)
        {
            order = (order ?? true) && d <= due;
        }

        Add(
            "period_order",
            ["service_period_start", "service_period_end", "document_date", "due_date"],
            order,
            "start ≤ end, date ≤ due"
        );
        return results;
    }
}

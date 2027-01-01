using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MusicianTax.Extraction;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.Archive;

/// <summary>The columns of a line item (keys of <see cref="LineItemFields"/> in snake case).</summary>
public static class LineColumns
{
    public const string Description = "description";
    public const string Quantity = "quantity";
    public const string UnitPrice = "unit_price";
    public const string VatRate = "vat_rate";
    public const string LineTotal = "line_total";

    /// <summary>Not a field of the document: the line's purpose for the tax draft (D43).</summary>
    public const string Purpose = "purpose";

    public static readonly IReadOnlyList<string> Values =
    [
        Description,
        Quantity,
        UnitPrice,
        VatRate,
        LineTotal,
    ];

    /// <summary>The extraction tag of a value column (<c>line_items[].quantity</c>).</summary>
    public static string Tag(string column) => "line_items[]." + column;
}

/// <summary>
/// One line of a corrected line-item table, in the new order (D43). <see cref="Source"/> is
/// the index of the stored line it continues, or null for a new line; stored lines that no
/// input continues are deleted. A text that is null keeps the stored value (nothing, for a
/// new line); an empty text clears it; anything else is parsed like a printed value.
/// <see cref="Purpose"/> is a purpose (<c>sheet_music</c>) or null for the document's own.
/// </summary>
public sealed record LineItemInput
{
    public int? Source { get; init; }

    public string? Description { get; init; }

    public string? Quantity { get; init; }

    public string? UnitPrice { get; init; }

    public string? VatRate { get; init; }

    public string? LineTotal { get; init; }

    public string? Purpose { get; init; }

    /// <summary>The text for a value column (see <see cref="LineColumns"/>).</summary>
    public string? Text(string column) =>
        column switch
        {
            LineColumns.Description => Description,
            LineColumns.Quantity => Quantity,
            LineColumns.UnitPrice => UnitPrice,
            LineColumns.VatRate => VatRate,
            LineColumns.LineTotal => LineTotal,
            LineColumns.Purpose => Purpose,
            _ => throw new ArgumentException($"{column} is not a line-item column."),
        };

    /// <summary>A copy with the text of one column (value columns and <c>purpose</c>) set.</summary>
    public LineItemInput With(string column, string? text) =>
        column switch
        {
            LineColumns.Description => this with { Description = text },
            LineColumns.Quantity => this with { Quantity = text },
            LineColumns.UnitPrice => this with { UnitPrice = text },
            LineColumns.VatRate => this with { VatRate = text },
            LineColumns.LineTotal => this with { LineTotal = text },
            LineColumns.Purpose => this with
            {
                Purpose = string.IsNullOrWhiteSpace(text) ? null : text.Trim(),
            },
            _ => throw new ArgumentException($"{column} is not a line-item column."),
        };
}

/// <summary>What is wrong with a line so that it cannot be saved.</summary>
/// <param name="Line">The 1-based line in the new table.</param>
/// <param name="Column">The column (<see cref="LineColumns"/>), or empty for the whole line.</param>
/// <param name="Code"><c>invalid</c> (does not parse), <c>rate</c> (not an allowed VAT rate), <c>purpose</c> (no such purpose), <c>no_total</c> (an added or edited line without a total) or <c>source</c> (no such stored line, or one continued twice).</param>
/// <param name="Text">The text that was typed.</param>
public sealed record LineItemError(int Line, string Column, string Code, string Text)
{
    /// <summary>An English sentence for the CLI and for exceptions.</summary>
    public string Message =>
        Code switch
        {
            "invalid" => $"line {Line}: \"{Text}\" is not a valid {Column.Replace('_', ' ')}",
            "rate" => $"line {Line}: the VAT rate must be 0 %, 7 % or 19 % (or empty)",
            "purpose" => $"line {Line}: \"{Text}\" is not a purpose",
            "no_total" => $"line {Line}: a line needs a total",
            _ => $"line {Line}: no stored line {Text}",
        };
}

/// <summary>A doubt about the corrected lines; they can still be saved.</summary>
/// <param name="Code">
/// <c>line_product</c>: quantity × unit price (<paramref name="Expected"/>) differs from the
/// line total (<paramref name="Value"/>); <c>lines_sum</c>: the sum of the lines
/// (<paramref name="Value"/>) is neither the net total (<paramref name="Expected"/>) nor the
/// gross total (<paramref name="Other"/>); <c>lines_vat</c>: the VAT the lines carry at
/// their rates (<paramref name="Value"/>) differs from the document's VAT
/// (<paramref name="Expected"/>), so net plus VAT of the lines is not the gross total;
/// <c>line_no_total</c>: a line without a total.
/// </param>
/// <param name="Line">The 1-based line, for the per-line codes.</param>
/// <param name="Value">The amount from the lines.</param>
/// <param name="Expected">The amount it should be.</param>
/// <param name="Other">A second amount it could be (the gross total).</param>
public sealed record LineItemWarning(
    string Code,
    int? Line = null,
    Money? Value = null,
    Money? Expected = null,
    Money? Other = null
)
{
    /// <summary>An English sentence for the CLI and the audit log.</summary>
    public string Message =>
        Code switch
        {
            "line_product" =>
                $"line {Line}: quantity × unit price is {Show(Expected)}, the line total {Show(this.Value)}",
            "lines_sum" =>
                $"the lines add up to {Show(this.Value)}; net total {Show(Expected)}, gross total {Show(Other)}",
            "lines_vat" => $"the lines carry {Show(this.Value)} VAT, the document {Show(Expected)}",
            _ => $"line {Line} has no total",
        };

    private static string Show(Money? m) =>
        m is { } x
            ? x.ToDecimal().ToString("0.00", CultureInfo.InvariantCulture) + " " + x.Currency.Code
            : "–";
}

/// <summary>The outcome of applying line-item inputs.</summary>
/// <param name="Fields">The document's fields with the new line items.</param>
/// <param name="Purposes">One purpose (or null) per new line.</param>
/// <param name="Errors">What keeps the lines from being saved.</param>
/// <param name="Warnings">Doubts about the new lines (<see cref="LineItemCorrections.Check"/>).</param>
/// <param name="Changes">The audit details, one JSON object per added, edited or deleted line.</param>
public sealed record LineItemResult(
    DocumentFields Fields,
    IReadOnlyList<string?> Purposes,
    IReadOnlyList<LineItemError> Errors,
    IReadOnlyList<LineItemWarning> Warnings,
    IReadOnlyList<string> Changes
);

/// <summary>
/// Corrections of line items (D43): edit, add and delete lines, stored like header
/// corrections (the extraction stays as read; the corrected lines replace the current
/// fields' lines; each change is audited with before and after). Values are parsed like
/// printed ones (German amounts and numbers, a rate with or without <c>%</c>).
/// </summary>
public static class LineItemCorrections
{
    /// <summary>The purposes a line can have: every purpose but <c>mixed</c> and <c>unknown</c>, which a split resolves.</summary>
    public static readonly IReadOnlyList<string> Purposes =
    [
        .. Enum.GetValues<Purpose>()
            .Where(p => p is not (Purpose.Mixed or Purpose.Unknown))
            .Select(p => JsonNamingPolicy.SnakeCaseLower.ConvertName(p.ToString())),
    ];

    /// <summary>The German VAT rates; a document in another currency may have any rate.</summary>
    public static readonly IReadOnlyList<decimal> GermanRates = [0m, 0.07m, 0.19m];

    /// <summary>The currency of a document's amounts (EUR if none is read).</summary>
    public static Currency CurrencyOf(DocumentFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return new[] { fields.GrossTotal, fields.NetTotal, fields.VatTotal }
            .Concat(fields.LineItems.Select(l => l.LineTotal))
            .OfType<FieldValue<Money>.Present>()
            .FirstOrDefault()
            ?.Value.Currency
            ?? Currency.Eur;
    }

    /// <summary>
    /// Applies <paramref name="inputs"/> to the stored lines of <paramref name="fields"/>.
    /// With a <paramref name="graph"/>, a typed value is looked up on the page for
    /// evidence (as for header corrections); without one (a preview) it has none.
    /// </summary>
    public static LineItemResult Apply(
        DocumentFields fields,
        IReadOnlyList<string?>? storedPurposes,
        IReadOnlyList<LineItemInput> inputs,
        WordGraph? graph = null
    )
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(inputs);
        var currency = CurrencyOf(fields);
        var stored = fields.LineItems;
        var errors = new List<LineItemError>();
        var changes = new List<string>();
        var lines = new List<LineItemFields>();
        var purposes = new List<string?>();
        var continued = new HashSet<int>();
        for (var i = 0; i < inputs.Count; i++)
        {
            var input = inputs[i];
            var n = i + 1;
            LineItemFields? before = null;
            string? purposeBefore = null;
            if (input.Source is { } s)
            {
                if (s < 0 || s >= stored.Count || !continued.Add(s))
                {
                    errors.Add(
                        new LineItemError(
                            n,
                            "",
                            "source",
                            (s + 1).ToString(CultureInfo.InvariantCulture)
                        )
                    );
                    continue;
                }

                before = stored[s];
                purposeBefore =
                    storedPurposes is not null && s < storedPurposes.Count
                        ? storedPurposes[s]
                        : null;
            }

            var node = JsonSerializer.SerializeToNode(before ?? Empty, Json.Compact)!.AsObject();
            var edited = false;
            foreach (var column in LineColumns.Values)
            {
                var text = input.Text(column);
                if (text is null)
                {
                    continue;
                }

                // A rate may be typed without its percent sign.
                text = text.Trim();
                if (column == LineColumns.VatRate && text.Length > 0 && !text.EndsWith('%'))
                {
                    text += " %";
                }

                if (Value(column, text, currency) is not { } parsed)
                {
                    errors.Add(new LineItemError(n, column, "invalid", text));
                    continue;
                }

                if (parsed is JsonValue rate && column == LineColumns.VatRate)
                {
                    var r = rate.GetValue<decimal>();
                    if (currency == Currency.Eur && !GermanRates.Contains(r))
                    {
                        errors.Add(new LineItemError(n, column, "rate", text));
                        continue;
                    }
                }

                var old = node[column];
                if (parsed is JsonObject { Count: 0 })
                {
                    // Cleared: not on the document.
                    if ((string?)old?["state"] != FieldStates.Absent)
                    {
                        node[column] = new JsonObject { ["state"] = FieldStates.Absent };
                        edited = true;
                    }

                    continue;
                }

                if (
                    (string?)old?["state"] == FieldStates.Present
                    && old["value"] is { } oldValue
                    && FieldCanon.Of(oldValue) == FieldCanon.Of(parsed)
                )
                {
                    continue;
                }

                var evidence = graph is null
                    ? null
                    : Corrections.Locate(graph, LineColumns.Tag(column), parsed, currency);
                node[column] = new JsonObject
                {
                    ["state"] = FieldStates.Present,
                    ["value"] = parsed,
                    ["visible_text"] = text.Trim(),
                    ["evidence"] = JsonSerializer.SerializeToNode<List<EvidenceRef>>(
                        evidence is null ? [] : [evidence],
                        Json.Compact
                    ),
                };
                edited = true;
            }

            var purpose = input.Purpose;
            if (purpose is not null && !Purposes.Contains(purpose))
            {
                errors.Add(new LineItemError(n, LineColumns.Purpose, "purpose", purpose));
                purpose = null;
            }

            var line = node.Deserialize<LineItemFields>(Json.Compact)!;
            if ((before is null || edited) && line.LineTotal is not FieldValue<Money>.Present)
            {
                errors.Add(new LineItemError(n, LineColumns.LineTotal, "no_total", ""));
            }

            lines.Add(line);
            purposes.Add(purpose);
            var number = n.ToString(CultureInfo.InvariantCulture);
            if (before is null)
            {
                changes.Add(
                    $"{{\"op\":\"add\",\"line\":{number},\"after\":{Describe(line, purpose)}}}"
                );
            }
            else if (edited || purpose != purposeBefore)
            {
                changes.Add(
                    $"{{\"op\":\"edit\",\"line\":{number},\"source\":{(input.Source!.Value + 1).ToString(CultureInfo.InvariantCulture)},\"before\":{Describe(before, purposeBefore)},\"after\":{Describe(line, purpose)}}}"
                );
            }
        }

        for (var s = 0; s < stored.Count; s++)
        {
            if (!continued.Contains(s))
            {
                var purposeBefore =
                    storedPurposes is not null && s < storedPurposes.Count
                        ? storedPurposes[s]
                        : null;
                changes.Add(
                    $"{{\"op\":\"delete\",\"source\":{(s + 1).ToString(CultureInfo.InvariantCulture)},\"before\":{Describe(stored[s], purposeBefore)}}}"
                );
            }
        }

        var updated = fields with { LineItems = lines };
        return new LineItemResult(updated, purposes, errors, Check(updated), changes);
    }

    private static readonly LineItemFields Empty = new()
    {
        Description = new FieldValue<string>.Absent(),
        Quantity = new FieldValue<decimal>.Absent(),
        UnitPrice = new FieldValue<decimal>.Absent(),
        VatRate = new FieldValue<decimal>.Absent(),
        LineTotal = new FieldValue<Money>.Absent(),
    };

    /// <summary>The parsed value as JSON; an empty object for a cleared text; null if it does not parse.</summary>
    private static JsonNode? Value(string column, string text, Currency currency)
    {
        var t = text.Trim();
        if (t.Length == 0)
        {
            return new JsonObject();
        }

        return Corrections.Parse(LineColumns.Tag(column), t, currency);
    }

    private static string Describe(LineItemFields line, string? purpose)
    {
        var node = JsonSerializer.SerializeToNode(line, Json.Compact)!.AsObject();
        node[LineColumns.Purpose] = purpose;
        return node.ToJsonString();
    }

    /// <summary>
    /// The doubts about a document's line items: a line without a total, quantity × unit
    /// price against the line total, the sum of the lines against the net and the gross
    /// total, and the VAT the lines carry at their rates against the document's VAT (so
    /// that net plus VAT of the lines gives the gross total).
    /// </summary>
    public static IReadOnlyList<LineItemWarning> Check(DocumentFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var warnings = new List<LineItemWarning>();
        var lines = fields.LineItems;
        if (lines.Count == 0)
        {
            return warnings;
        }

        static Money? M(FieldValue<Money> v) => v is FieldValue<Money>.Present p ? p.Value : null;
        static decimal? N(FieldValue<decimal> v) =>
            v is FieldValue<decimal>.Present p ? p.Value : null;
        var currency = CurrencyOf(fields);
        for (var i = 0; i < lines.Count; i++)
        {
            var total = M(lines[i].LineTotal);
            if (total is null)
            {
                warnings.Add(new LineItemWarning("line_no_total", i + 1));
                continue;
            }

            if (N(lines[i].Quantity) is { } q && N(lines[i].UnitPrice) is { } price)
            {
                var product = (long)
                    Math.Round(
                        q * price * total.Value.Currency.MinorPerMajor,
                        MidpointRounding.AwayFromZero
                    );
                if (Math.Abs(product - total.Value.Minor) > 1)
                {
                    warnings.Add(
                        new LineItemWarning(
                            "line_product",
                            i + 1,
                            total,
                            new Money(product, total.Value.Currency)
                        )
                    );
                }
            }
        }

        var totals = lines.Select(l => M(l.LineTotal)).ToList();
        if (totals.Any(t => t is null) || totals.Any(t => t!.Value.Currency != currency))
        {
            return warnings;
        }

        var sum = totals.Sum(t => t!.Value.Minor);
        var net = M(fields.NetTotal);
        var gross = M(fields.GrossTotal);
        if (net is null && gross is null)
        {
            return warnings;
        }

        var basis = LineSplit.IsGross(sum, net?.Minor, gross?.Minor, lines.Count);
        if (basis is not { } isGross)
        {
            warnings.Add(
                new LineItemWarning("lines_sum", null, new Money(sum, currency), net, gross)
            );
            return warnings;
        }

        var docVat = M(fields.VatTotal)?.Minor
            ?? (net is { } n && gross is { } g ? g.Minor - n.Minor : null);
        if (docVat is not { } expected || lines.Any(l => N(l.VatRate) is null))
        {
            return warnings;
        }

        var lineVat = lines
            .GroupBy(l => N(l.VatRate)!.Value)
            .Sum(g => LineSplit.Vat(g.Sum(l => M(l.LineTotal)!.Value.Minor), g.Key, isGross));
        if (Math.Abs(Math.Abs(lineVat) - Math.Abs(expected)) > Math.Max(1, lines.Count))
        {
            warnings.Add(
                new LineItemWarning(
                    "lines_vat",
                    null,
                    new Money(lineVat, currency),
                    new Money(expected, currency)
                )
            );
        }

        return warnings;
    }

    /// <summary>The draft lines of a document whose line items the user corrected, or null.</summary>
    public static IReadOnlyList<DraftLine>? DraftLines(DocumentRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.LinePurposes is not { } purposes)
        {
            return null;
        }

        var lines = row.Fields.LineItems;
        var result = new List<DraftLine>();
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].LineTotal is FieldValue<Money>.Present total)
            {
                result.Add(
                    new DraftLine(
                        i < purposes.Count ? purposes[i] : null,
                        total.Value,
                        lines[i].VatRate is FieldValue<decimal>.Present r ? r.Value : null
                    )
                );
            }
        }

        // Lines in another currency than the document's totals cannot split them.
        var currency = CurrencyOf(row.Fields);
        return result.Count > 0 && result.All(l => l.Total.Currency == currency) ? result : null;
    }
}

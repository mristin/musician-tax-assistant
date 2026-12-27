namespace MusicianTax.Extraction;

/// <summary>
/// The rule baseline M0 (DESIGN.md §7.5.4): header fields from value types and the label
/// to the left of or above a value. It writes tag probabilities (1 for the chosen tag) so
/// that the same decoder turns them into fields. Tables are not covered.
/// </summary>
public static class RuleTagger
{
    private static readonly Dictionary<string, string> MoneyByLabel = new(StringComparer.Ordinal)
    {
        ["net"] = "net_total",
        ["vat"] = "vat_total",
        ["gross"] = "gross_total",
        ["opening"] = "opening_balance",
        ["closing"] = "closing_balance",
    };

    private static readonly Dictionary<string, string> DateByLabel = new(StringComparer.Ordinal)
    {
        ["date"] = "document_date",
        ["due"] = "due_date",
        ["period"] = "service_period_start",
    };

    public static float[] Tag(WordGraph graph, string predictedClass)
    {
        var n = graph.Count;
        var tagCount = Tags.All.Count;
        var p = new float[n * tagCount];
        var tag = new int[n];
        var info = graph.Words.Select(w => WordInfo.Of(w.Text)).ToArray();
        var group = graph.Words.Select(w => Lexicon.GroupOf(w.Text)).ToArray();
        var statement = predictedClass == "bank_statement";

        string Label(int i)
        {
            var line = graph.Lines[graph.LineOf[i]];
            for (var k = graph.PositionInLine[i] - 1; k >= 0; k--)
            {
                if (group[line[k]] != 0)
                {
                    return Lexicon.Groups[group[line[k]]];
                }
            }

            // The previous line on the same page, a word overlapping horizontally.
            var li = graph.LineOf[i];
            var w = graph.Words[i];
            if (li > 0)
            {
                foreach (var j in graph.Lines[li - 1])
                {
                    var o = graph.Words[j];
                    if (
                        o.Page == w.Page
                        && Math.Min(o.Box.X1, w.Box.X1) > Math.Max(o.Box.X0, w.Box.X0)
                        && group[j] != 0
                    )
                    {
                        return Lexicon.Groups[group[j]];
                    }
                }
            }

            return "none";
        }

        for (var i = 0; i < n; i++)
        {
            var t = info[i];
            if (t.Amount && MoneyByLabel.TryGetValue(Label(i), out var money))
            {
                tag[i] = Tags.Index(money);
            }
            else if (t.Date && DateByLabel.TryGetValue(Label(i), out var date))
            {
                tag[i] = Tags.Index(date);
            }
            else if (t.VatId)
            {
                tag[i] = Tags.Index("issuer_vat_id");
            }
            else if (t.TaxNumber)
            {
                tag[i] = Tags.Index("issuer_tax_number");
            }
        }

        // IBAN: the words after an "IBAN" keyword on its line.
        foreach (var line in graph.Lines)
        {
            for (var k = 0; k < line.Length; k++)
            {
                if (
                    Lexicon.Groups[group[line[k]]] == "iban"
                    && graph
                        .Words[line[k]]
                        .Text.StartsWith("IBAN", StringComparison.OrdinalIgnoreCase)
                )
                {
                    var ibanTag = Tags.Index(statement ? "account_iban" : "issuer_iban");
                    for (var m = k + 1; m < line.Length && m <= k + 9; m++)
                    {
                        if (info[line[m]].IbanPart || info[line[m]].Iban)
                        {
                            tag[line[m]] = ibanTag;
                        }
                        else
                        {
                            break;
                        }
                    }
                }

                // Document number: the first word with a digit after a "number" keyword.
                if (Lexicon.Groups[group[line[k]]] == "number")
                {
                    for (var m = k + 1; m < line.Length && m <= k + 3; m++)
                    {
                        if (graph.Words[line[m]].Text.Any(char.IsDigit) && tag[line[m]] == 0)
                        {
                            tag[line[m]] = Tags.Index("document_number");
                            break;
                        }
                    }
                }
            }
        }

        // Issuer: the top line of page 1 unless it is a title.
        var top = graph
            .Lines.Where(l => l.Length > 0 && graph.Words[l[0]].Page == 1)
            .OrderBy(l => l.Min(i => graph.Words[i].Box.Y0))
            .FirstOrDefault(l => !l.Any(i => Lexicon.Groups[group[i]] == "title"));
        if (top is not null)
        {
            foreach (var i in top)
            {
                if (tag[i] == 0)
                {
                    tag[i] = Tags.Index("issuer_name");
                }
            }
        }

        // The first row with a tag wins: later rows score 1/2, 1/3, … so that rules never
        // produce ambiguous fields by ties.
        var rank = new Dictionary<int, int>();
        var lastLine = new Dictionary<int, int>();
        for (var l = 0; l < graph.Lines.Count; l++)
        {
            foreach (var i in graph.Lines[l])
            {
                var t = tag[i];
                if (t == 0)
                {
                    p[i * tagCount] = 1;
                    continue;
                }

                if (lastLine.GetValueOrDefault(t, -1) != l)
                {
                    rank[t] = rank.GetValueOrDefault(t) + 1;
                    lastLine[t] = l;
                }

                p[i * tagCount + t] = 1f / rank[t];
            }
        }

        return p;
    }
}

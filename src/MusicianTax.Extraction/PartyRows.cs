using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.Extraction;

/// <summary>
/// Names printed next to a party label (D40): "Veranstalter | Konzertbüro Nord GmbH" in a
/// form, "Auftraggeber: Musikschule Am Markt" in a letter. The tagger learns where its
/// training layouts put the parties; no training layout labels them, so a form that does
/// is read with this rule when the tagger finds no name at all.
/// </summary>
public static partial class Decoder
{
    /// <summary>
    /// The score of a name read from a label row: below <see cref="ReviewScore"/>, so the
    /// value is listed for review.
    /// </summary>
    public const double LabelRowScore = 0.5;

    /// <summary>A horizontal gap wider than this many word heights ends the value.</summary>
    private const double LabelValueGap = 2.5;

    /// <summary>Words of a value read from a label row, at most.</summary>
    private const int LabelValueWords = 8;

    /// <summary>
    /// Party labels of contracts. The user is the artist or teacher (Auftragnehmer); the
    /// other party issues the contract. Written from general German contract usage.
    /// </summary>
    private static readonly HashSet<string> ContractIssuerLabels = new(StringComparer.Ordinal)
    {
        "auftraggeber",
        "auftraggeberin",
        "veranstalter",
        "veranstalterin",
        "konzertveranstalter",
        "träger",
    };

    private static readonly HashSet<string> ContractRecipientLabels = new(StringComparer.Ordinal)
    {
        "auftragnehmer",
        "auftragnehmerin",
        "künstler",
        "künstlerin",
        "musiker",
        "musikerin",
        "lehrkraft",
        "dozent",
        "dozentin",
        "honorarkraft",
        "mitwirkende",
        "mitwirkender",
    };

    /// <summary>
    /// The label group of a word: "issuer_name", "recipient_name" or null. Every class reads
    /// the issuer labels of the lexicon (Absender, Verkäufer, Vermieter …); contracts also
    /// read their party labels. The other words of the issuer group stay issuer labels
    /// in contracts too.
    /// </summary>
    internal static string? PartyLabel(string text, string cls)
    {
        // A quoted role ("im Folgenden „Veranstalter“") names a party, it does not label one.
        var f = TextNormalizer.Fold(text).TrimEnd(':');
        if (f.Length == 0 || !char.IsLetter(text[0]))
        {
            return null;
        }

        // Gender-inclusive forms read as their base: "Künstler/in", "Künstler*in", "Mitwirkende/r".
        var cut = f.IndexOfAny(['/', '*']);
        if (cut > 0 && f.Length - cut <= 4)
        {
            f = f[..cut];
        }

        if (cls == "contract")
        {
            if (ContractIssuerLabels.Contains(f))
            {
                return "issuer_name";
            }

            if (ContractRecipientLabels.Contains(f))
            {
                return "recipient_name";
            }

            return Lexicon.GroupOf(text) == Lexicon.Index("issuer") ? "issuer_name" : null;
        }

        // Outside contracts only the unambiguous issuer roles; English "from" is too common.
        return Lexicon.GroupOf(text) == Lexicon.Index("issuer") && f != "from"
            ? "issuer_name"
            : null;
    }

    /// <summary>
    /// Entities for the name fields the tagger left without any entity: on a visual row, a
    /// party label that starts the row or a column of it, followed by the name. The name is
    /// the words after the label up to the next column gap, a comma (an address follows) or
    /// <see cref="LabelValueWords"/> words; it must hold a word of letters and must not
    /// start with another party label (a signature line "Auftraggeber Auftragnehmer").
    /// </summary>
    internal static List<Entity> LabelledParties(
        WordGraph graph,
        IReadOnlyList<Entity> tagged,
        string cls,
        Func<string, bool> applies
    )
    {
        var result = new List<Entity>();
        string[] fields = cls == "contract" ? ["issuer_name", "recipient_name"] : ["issuer_name"];
        var wanted = fields
            .Where(f => applies(f) && !tagged.Any(e => e.Tag == f))
            .ToHashSet(StringComparer.Ordinal);
        if (wanted.Count == 0)
        {
            return result;
        }

        foreach (var line in graph.Lines)
        {
            for (var k = 0; k + 1 < line.Length; k++)
            {
                var label = graph.Words[line[k]];
                var field = PartyLabel(label.Text, cls);
                if (field is null || !wanted.Contains(field))
                {
                    continue;
                }

                // The label starts the row or a column of it.
                if (k > 0 && !Gap(graph, line[k - 1], line[k]))
                {
                    continue;
                }

                var nodes = new List<int>();
                for (var m = k + 1; m < line.Length && nodes.Count < LabelValueWords; m++)
                {
                    var word = graph.Words[line[m]];
                    if (nodes.Count > 0 && Gap(graph, line[m - 1], line[m]))
                    {
                        break;
                    }

                    var text = word.Text.TrimEnd(',');
                    if (text.Length > 0 && text != ":" && text != "–" && text != "-")
                    {
                        nodes.Add(line[m]);
                    }

                    if (word.Text.EndsWith(',') && nodes.Count > 0)
                    {
                        break;
                    }
                }

                var info = nodes.Select(i => WordInfo.Of(graph.Words[i].Text)).ToList();
                if (
                    nodes.Count == 0
                    || PartyLabel(graph.Words[nodes[0]].Text, cls) is not null
                    || !info.Any(t => t.AlphaShare >= 0.6f && t.UpperInitial)
                    || info.Any(t => t.Amount || t.Date)
                )
                {
                    continue;
                }

                var words = nodes.Select(i => graph.Words[i]).ToList();
                result.Add(
                    new Entity(
                        field,
                        nodes,
                        [.. words.Select(w => w.Id)],
                        string.Join(' ', words.Select(w => w.Text)).TrimEnd(','),
                        LabelRowScore,
                        words[0].Page,
                        BBox.UnionAll(words.Select(w => w.Box)),
                        nodes.Average(i => graph.RowY[i])
                    )
                );
            }
        }

        return result;
    }

    /// <summary>Whether a column gap lies between two neighbours of a row.</summary>
    private static bool Gap(WordGraph graph, int a, int b)
    {
        var ba = graph.Words[a].Box;
        var bb = graph.Words[b].Box;
        return bb.X0 - ba.X1 > LabelValueGap * Math.Max(ba.Height, bb.Height);
    }
}

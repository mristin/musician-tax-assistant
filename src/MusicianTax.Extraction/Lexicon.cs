using MusicianTax.Features;

namespace MusicianTax.Extraction;

/// <summary>
/// Keyword groups of field labels in German and English (DESIGN.md §7.5.3). Written from
/// general knowledge of invoices, receipts and bank statements, not from the generator's
/// label lists; a word belongs to at most one group.
/// </summary>
public static class Lexicon
{
    /// <summary>Group names; index 0 is "no group".</summary>
    public static readonly IReadOnlyList<string> Groups =
    [
        "none",
        "number",
        "date",
        "period",
        "due",
        "customer",
        "vat_id",
        "tax_number",
        "iban",
        "net",
        "vat",
        "gross",
        "reference",
        "opening",
        "closing",
        "quantity",
        "unit_price",
        "amount",
        "description",
        "rate",
        "booking",
        "counterparty",
        "balance",
        "title",
        "issuer",
        "signature",
    ];

    private static readonly Dictionary<string, int> Words = Build(
        new Dictionary<string, string[]>
        {
            ["number"] =
            [
                "nr",
                "nr.",
                "no",
                "no.",
                "nummer",
                "number",
                "rechnungsnr",
                "rechnungsnummer",
                "belegnummer",
                "beleg-nr",
                "bon-nr",
                "bonnummer",
                "quittungsnummer",
                "vertragsnr",
                "vertragsnummer",
                "aktenzeichen",
                "az",
                "police",
                "policy",
                "versicherungsnummer",
                "versicherungsschein-nr",
                "mitgliedsnr",
                "mitgliedsnummer",
                "kennziffer",
                "auszugsnummer",
                "#",
                "trans",
                "ref",
                "ref.",
                "zeichen",
                "kundennummer",
                "id",
            ],
            ["date"] =
            [
                "datum",
                "rechnungsdatum",
                "belegdatum",
                "ausstellungsdatum",
                "date",
                "dated",
                "issued",
                "issue",
                "vom",
            ],
            ["period"] =
            [
                "leistungszeitraum",
                "leistungsdatum",
                "lieferdatum",
                "zeitraum",
                "period",
                "supply",
                "service",
                "abrechnungszeitraum",
                "aufenthalt",
                "anreise",
                "abreise",
                "laufzeit",
                "versicherungsjahr",
                "bis",
                "until",
            ],
            ["due"] =
            [
                "fällig",
                "fälligkeit",
                "zahlbar",
                "zahlungsziel",
                "due",
                "payable",
                "spätestens",
            ],
            ["customer"] =
            [
                "kunde",
                "empfänger",
                "rechnungsempfänger",
                "an",
                "bill",
                "billed",
                "customer",
                "gast",
                "guest",
                "versicherungsnehmer",
                "kontoinhaber",
                "inhaber",
                "zwischen",
            ],
            ["vat_id"] =
            [
                "ust-idnr",
                "ust-id",
                "ustidnr",
                "ust-id-nr",
                "umsatzsteuer-id",
                "umsatzsteuer-identifikationsnummer",
                "vat",
                "vat-id",
            ],
            ["tax_number"] = ["steuernummer", "st-nr", "stnr", "steuer-nr", "tax"],
            ["iban"] = ["iban", "bic", "bankverbindung", "konto", "account", "bank"],
            ["net"] = ["netto", "nettobetrag", "net", "subtotal", "zwischensumme", "summe netto"],
            ["vat"] =
            [
                "mwst",
                "mwst.",
                "ust",
                "ust.",
                "umsatzsteuer",
                "mehrwertsteuer",
                "enthaltene",
                "enthalten",
                "inkl",
                "inkl.",
                "zzgl",
                "zzgl.",
                "versicherungsteuer",
            ],
            ["gross"] =
            [
                "brutto",
                "gesamt",
                "gesamtbetrag",
                "summe",
                "total",
                "endbetrag",
                "rechnungsbetrag",
                "zahlen",
                "zahlbetrag",
                "beitrag",
                "jahresbeitrag",
                "honorar",
            ],
            ["reference"] =
            [
                "verwendungszweck",
                "zahlungsreferenz",
                "referenz",
                "reference",
                "angeben",
                "betreff",
            ],
            ["opening"] = ["alter", "anfangssaldo", "opening", "previous", "vortrag"],
            ["closing"] = ["neuer", "endsaldo", "closing", "new", "schlusssaldo"],
            ["quantity"] = ["menge", "anzahl", "qty", "quantity", "stk", "stk.", "stück", "nächte"],
            ["unit_price"] =
            [
                "einzelpreis",
                "ep",
                "preis",
                "unit",
                "price",
                "e-preis",
                "stückpreis",
            ],
            ["amount"] =
            [
                "betrag",
                "amount",
                "gesamtpreis",
                "eur",
                "euro",
                "wert",
                "soll",
                "haben",
            ],
            ["description"] =
            [
                "beschreibung",
                "bezeichnung",
                "leistung",
                "artikel",
                "description",
                "item",
                "position",
                "pos",
                "pos.",
                "titel",
                "werk",
                "details",
            ],
            ["rate"] = ["satz", "steuersatz", "rate", "%", "prozent"],
            ["booking"] = ["buchungstag", "buchung", "valuta", "wertstellung", "booking", "value"],
            ["counterparty"] =
            [
                "auftraggeber",
                "begünstigter",
                "zahlungsempfänger",
                "name",
                "payee",
                "counterparty",
                "gegenkonto",
            ],
            ["balance"] = ["kontostand", "saldo", "balance", "stand"],
            ["title"] =
            [
                "rechnung",
                "invoice",
                "gutschrift",
                "quittung",
                "kassenbon",
                "beleg",
                "receipt",
                "kontoauszug",
                "statement",
                "abrechnung",
                "vertrag",
                "contract",
                "bescheid",
                "folio",
            ],
            ["issuer"] =
            [
                "absender",
                "aussteller",
                "rechnungssteller",
                "leistungserbringer",
                "veranstalter",
                "vermieter",
                "verkäufer",
                "lieferant",
                "anbieter",
                "versicherer",
                "from",
                "seller",
                "supplier",
                "vendor",
                "issuer",
                "provider",
                "landlord",
            ],
            ["signature"] =
            [
                "unterschrift",
                "stempel",
                "gez",
                "unterzeichnet",
                "signature",
                "signed",
                "authorised",
                "authorized",
            ],
        }
    );

    /// <summary>The group index of a word (0 if none).</summary>
    public static int GroupOf(string word)
    {
        var f = TextNormalizer.Fold(word).TrimEnd(':', '.');
        if (f.Length == 0)
        {
            return 0;
        }

        if (Words.TryGetValue(f, out var g))
        {
            return g;
        }

        // Compounds: "Rechnungsnummer:" → number, "Gesamtbetrag" → gross.
        if (
            f.EndsWith("nummer", StringComparison.Ordinal)
            || f.EndsWith("-nr", StringComparison.Ordinal)
        )
        {
            return Index("number");
        }

        if (f.EndsWith("datum", StringComparison.Ordinal))
        {
            return Index("date");
        }

        return 0;
    }

    public static int Index(string group)
    {
        for (var i = 0; i < Groups.Count; i++)
        {
            if (Groups[i] == group)
            {
                return i;
            }
        }

        throw new ArgumentException($"Unknown keyword group {group}");
    }

    private static Dictionary<string, int> Build(Dictionary<string, string[]> groups)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (group, words) in groups)
        {
            var index = Index(group);
            foreach (var w in words)
            {
                result.TryAdd(w.TrimEnd(':', '.'), index);
            }
        }

        return result;
    }
}

using System.Globalization;
using System.Text;
using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>
/// Turns canonical values into visible strings under a <see cref="LocaleStyle"/>. Every
/// realized string is produced from a canonical value, so annotations can store both the
/// visible text and the normalized value. Only normal spaces are emitted, never no-break
/// spaces, so tokenization is unambiguous.
/// </summary>
public sealed class Formatter
{
    /// <summary>The German name of a month (1–12).</summary>
    public static string GermanMonth(int month) => GermanMonths[month - 1];

    private static readonly string[] GermanMonths =
    [
        "Januar",
        "Februar",
        "März",
        "April",
        "Mai",
        "Juni",
        "Juli",
        "August",
        "September",
        "Oktober",
        "November",
        "Dezember",
    ];

    private static readonly string[] EnglishMonths =
    [
        "Jan",
        "Feb",
        "Mar",
        "Apr",
        "May",
        "Jun",
        "Jul",
        "Aug",
        "Sep",
        "Oct",
        "Nov",
        "Dec",
    ];

    public Formatter(LocaleStyle style) => Style = style;

    public LocaleStyle Style { get; }

    public bool English => Style.Language == "en";

    /// <summary>A date in the document's style.</summary>
    public string Date(DateOnly d) =>
        Style.DateStyle switch
        {
            DateStyle.GermanNumeric => $"{d.Day:00}.{d.Month:00}.{d.Year:0000}",
            DateStyle.GermanShort => $"{d.Day:00}.{d.Month:00}.{d.Year % 100:00}",
            DateStyle.GermanLong => $"{d.Day}. {GermanMonths[d.Month - 1]} {d.Year}",
            DateStyle.Iso => $"{d.Year:0000}-{d.Month:00}-{d.Day:00}",
            DateStyle.EnglishLong => $"{EnglishMonths[d.Month - 1]} {d.Day}, {d.Year}",
            DateStyle.BritishNumeric => $"{d.Day:00}/{d.Month:00}/{d.Year:0000}",
            DateStyle.UsNumeric => $"{d.Month:00}/{d.Day:00}/{d.Year:0000}",
            _ => throw new InvalidOperationException(),
        };

    /// <summary>Whether a realized date can be read with day and month swapped.</summary>
    public bool IsAmbiguousDate(DateOnly d) =>
        Style.DateStyle is DateStyle.BritishNumeric or DateStyle.UsNumeric
        && d.Day <= 12
        && d.Day != d.Month;

    /// <summary>The other reading of an ambiguous numeric date.</summary>
    public static DateOnly Swapped(DateOnly d) => new(d.Year, d.Day, d.Month);

    /// <summary>A number with <paramref name="decimals"/> decimals and the style's separators.</summary>
    public string Number(decimal value, int decimals)
    {
        var abs = Math.Abs(Math.Round(value, decimals, MidpointRounding.AwayFromZero));
        var s = abs.ToString(
            "F" + decimals.ToString(CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture
        );
        var parts = s.Split('.');
        var (dec, group) = Style.NumberStyle switch
        {
            NumberStyle.German => (",", "."),
            NumberStyle.GermanNoGrouping => (",", ""),
            NumberStyle.English => (".", ","),
            NumberStyle.SpaceGrouped => (",", " "),
            _ => throw new InvalidOperationException(),
        };
        var intPart = Group(parts[0], group);
        var result = parts.Length > 1 ? intPart + dec + parts[1] : intPart;
        return value < 0 ? "-" + result : result;
    }

    /// <summary>A quantity: integer if whole, otherwise with the needed decimals (max. 3).</summary>
    public string Quantity(decimal q)
    {
        var decimals =
            q == decimal.Truncate(q)
                ? 0
                : (Math.Round(q, 1) == q ? 1 : (Math.Round(q, 2) == q ? 2 : 3));
        return Number(q, decimals);
    }

    /// <summary>A rate such as <c>19 %</c> or <c>19%</c>.</summary>
    public string Percent(decimal rate)
    {
        var pct = rate * 100m;
        var n = Number(pct, pct == decimal.Truncate(pct) ? 0 : 1);
        return English ? n + "%" : n + " %";
    }

    /// <summary>An amount of money with currency and negative style.</summary>
    public string Money(Money m, bool withCurrency = true)
    {
        var number = Number(Math.Abs(m.ToDecimal()), m.Currency.Exponent);
        var style = withCurrency ? Style.CurrencyStyle : CurrencyStyle.None;
        var sym = Symbol(m.Currency);
        var core = style switch
        {
            CurrencyStyle.SymbolAfter => sym.Length == 1
                ? number + " " + sym
                : number + " " + m.Currency.Code,
            CurrencyStyle.SymbolBefore => sym.Length == 1
                ? sym + number
                : m.Currency.Code + " " + number,
            CurrencyStyle.CodeBefore => m.Currency.Code + " " + number,
            CurrencyStyle.CodeAfter => number + " " + m.Currency.Code,
            _ => number,
        };
        if (!m.IsNegative)
        {
            return core;
        }

        return Style.NegativeStyle switch
        {
            NegativeStyle.LeadingMinus => "-" + core,
            NegativeStyle.TrailingMinus => core + "-",
            NegativeStyle.Parentheses => "(" + core + ")",
            _ => throw new InvalidOperationException(),
        };
    }

    /// <summary>A unit price in major units (may have more decimals than the currency).</summary>
    public string UnitPrice(decimal price, Currency currency)
    {
        var decimals = Math.Round(price, currency.Exponent) == price ? currency.Exponent : 3;
        return Number(price, decimals);
    }

    public static string Symbol(Currency c) =>
        c.Code switch
        {
            "EUR" => "€",
            "GBP" => "£",
            "USD" => "$",
            "JPY" => "¥",
            _ => c.Code,
        };

#pragma warning disable CA1822 // Part of the formatter API for symmetry with the other members.
    public string Iban(string iban) => Schema.Iban.Format(iban);
#pragma warning restore CA1822

    private static string Group(string digits, string sep)
    {
        if (sep.Length == 0 || digits.Length <= 3)
        {
            return digits;
        }

        var sb = new StringBuilder();
        var first = digits.Length % 3;
        if (first > 0)
        {
            sb.Append(digits, 0, first);
        }

        for (var i = first; i < digits.Length; i += 3)
        {
            if (sb.Length > 0)
            {
                sb.Append(sep);
            }

            sb.Append(digits, i, 3);
        }

        return sb.ToString();
    }
}

/// <summary>Label vocabulary per language and variant.</summary>
public static class Labels
{
    private static readonly Dictionary<string, (string[] De, string[] En)> Vocabulary = new(
        StringComparer.Ordinal
    )
    {
        ["invoice_title"] = (
            ["Rechnung", "RECHNUNG", "Rechnung", "Honorarrechnung"],
            ["Invoice", "INVOICE", "Tax Invoice", "Invoice"]
        ),
        ["credit_note_title"] = (
            ["Gutschrift", "GUTSCHRIFT", "Gutschrift (Abrechnung)", "Gutschrift"],
            ["Credit Note", "CREDIT NOTE", "Self-billing statement", "Credit Note"]
        ),
        ["supplier_credit_title"] = (
            ["Gutschrift", "Rechnungskorrektur", "Gutschrift (Retoure)", "GUTSCHRIFT"],
            ["Credit Note", "CREDIT NOTE", "Credit memo", "Credit Note"]
        ),
        ["cancellation_title"] = (
            ["Stornorechnung", "Storno", "Rechnungskorrektur (Storno)", "STORNORECHNUNG"],
            ["Cancellation", "Credit memo", "Cancellation invoice", "CANCELLATION"]
        ),
        ["receipt_title"] = (
            ["Kassenbon", "Quittung", "Beleg", "Kassenbeleg"],
            ["Receipt", "RECEIPT", "Sales receipt", "Receipt"]
        ),
        ["folio_title"] = (
            ["Hotelrechnung", "Rechnung / Folio", "Zimmerrechnung", "Gastrechnung"],
            ["Guest folio", "Hotel bill", "Folio", "Guest bill"]
        ),
        ["number"] = (
            ["Rechnungsnr.", "Rechnungsnummer", "Beleg-Nr.", "Rechnung Nr."],
            ["Invoice No.", "Invoice number", "No.", "Reference"]
        ),
        ["receipt_number"] = (
            ["Bon-Nr.", "Beleg-Nr.", "Belegnummer", "Quittung Nr."],
            ["Receipt No.", "Receipt #", "Trans. No.", "No."]
        ),
        ["contract_number"] = (
            ["Vertragsnr.", "Vertragsnummer", "Az.", "Vertrag Nr."],
            ["Contract No.", "Contract ref.", "Ref.", "No."]
        ),
        ["policy_number"] = (
            ["Versicherungsschein-Nr.", "Vertragsnummer", "Police", "Versicherungsnummer"],
            ["Policy No.", "Policy number", "Policy", "Ref."]
        ),
        ["file_number"] = (
            ["Aktenzeichen", "Steuernummer", "Unser Zeichen", "Az."],
            ["Reference", "File No.", "Ref.", "Our ref."]
        ),
        ["member_number"] = (
            ["Versicherungsnummer", "Mitgliedsnr.", "Kennziffer", "Az."],
            ["Member No.", "Reference", "Member ID", "Ref."]
        ),
        ["statement_number"] = (
            ["Kontoauszug Nr.", "Auszug", "Auszugsnummer", "Kontoauszug"],
            ["Statement No.", "Statement", "No.", "Statement"]
        ),
        ["date"] = (
            ["Datum", "Rechnungsdatum", "Belegdatum", "Ausstellungsdatum"],
            ["Date", "Invoice date", "Issue date", "Dated"]
        ),
        ["service_period"] = (
            ["Leistungszeitraum", "Leistungsdatum", "Lieferdatum", "Zeitraum"],
            ["Service period", "Date of supply", "Period", "Service date"]
        ),
        ["due_date"] = (
            ["Fällig am", "Zahlbar bis", "Fälligkeit", "Zahlungsziel"],
            ["Due date", "Payable by", "Due", "Payment due"]
        ),
        ["customer"] = (
            ["Kunde", "Rechnungsempfänger", "An", "Empfänger"],
            ["Bill to", "Customer", "To", "Billed to"]
        ),
        ["vat_id"] = (
            ["USt-IdNr.", "USt-ID", "Umsatzsteuer-ID", "USt.-IdNr."],
            ["VAT ID", "VAT No.", "VAT reg. no.", "Tax ID"]
        ),
        ["tax_number"] = (
            ["Steuernummer", "St.-Nr.", "Steuer-Nr.", "StNr."],
            ["Tax number", "Tax No.", "Tax ref.", "Tax number"]
        ),
        ["iban"] = (
            ["IBAN", "IBAN", "Bankverbindung IBAN", "IBAN"],
            ["IBAN", "IBAN", "Bank IBAN", "IBAN"]
        ),
        ["bic"] = (["BIC", "BIC", "SWIFT/BIC", "BIC"], ["BIC", "SWIFT", "BIC/SWIFT", "BIC"]),
        ["position"] = (["Pos.", "Pos", "Nr.", "#"], ["Item", "#", "No.", "Line"]),
        ["description"] = (
            ["Beschreibung", "Bezeichnung", "Leistung", "Artikel"],
            ["Description", "Item", "Service", "Details"]
        ),
        ["quantity"] = (["Menge", "Anz.", "Anzahl", "Menge"], ["Qty", "Quantity", "Units", "Qty."]),
        ["unit"] = (["Einheit", "Einh.", "ME", "Einheit"], ["Unit", "Unit", "UoM", "Unit"]),
        ["unit_price"] = (
            ["Einzelpreis", "E-Preis", "Preis/Einh.", "Einzelpr."],
            ["Unit price", "Price", "Rate", "Unit cost"]
        ),
        ["vat_rate"] = (
            ["USt.", "MwSt.", "USt-Satz", "Steuer"],
            ["VAT", "Tax", "VAT %", "Tax rate"]
        ),
        ["amount"] = (
            ["Betrag", "Gesamt", "Summe", "Preis"],
            ["Amount", "Total", "Line total", "Amount"]
        ),
        ["net"] = (
            ["Nettobetrag", "Summe netto", "Netto", "Zwischensumme"],
            ["Net amount", "Subtotal", "Net", "Total excl. VAT"]
        ),
        ["vat"] = (
            ["zzgl. USt.", "MwSt.", "Umsatzsteuer", "zzgl. MwSt."],
            ["VAT", "Tax", "VAT amount", "Sales tax"]
        ),
        ["vat_contained"] = (
            ["enthaltene MwSt.", "darin enth. USt.", "inkl. MwSt.", "MwSt.-Anteil"],
            ["incl. VAT", "VAT included", "of which VAT", "Tax included"]
        ),
        ["gross"] = (
            ["Gesamtbetrag", "Rechnungsbetrag", "Summe brutto", "Endbetrag"],
            ["Total", "Total due", "Amount due", "Grand total"]
        ),
        ["total_receipt"] = (
            ["SUMME", "Gesamt", "Zu zahlen", "Summe EUR"],
            ["TOTAL", "Total", "Amount", "Total paid"]
        ),
        ["second_total"] = (
            ["Betrag", "Summe", "Total", "Zahlbetrag"],
            ["Amount", "Sum", "Balance", "Payable"]
        ),
        ["carry_over"] = (
            ["Übertrag", "Übertrag", "Zwischensumme Übertrag", "Übertrag von Seite"],
            ["Carried forward", "Brought forward", "Carried over", "Subtotal c/f"]
        ),
        ["page"] = (["Seite", "Seite", "Blatt", "S."], ["Page", "Page", "p.", "Sheet"]),
        ["payment_reference"] = (
            ["Verwendungszweck", "Bitte angeben", "Zahlungsreferenz", "Referenz"],
            ["Payment reference", "Reference", "Please quote", "Ref."]
        ),
        ["opening_balance"] = (
            ["Alter Kontostand", "Anfangssaldo", "Saldo alt", "Kontostand am Anfang"],
            ["Opening balance", "Balance brought forward", "Previous balance", "Opening"]
        ),
        ["closing_balance"] = (
            ["Neuer Kontostand", "Endsaldo", "Saldo neu", "Kontostand am Ende"],
            ["Closing balance", "New balance", "Balance", "Closing"]
        ),
        ["booking_date"] = (
            ["Buchung", "Datum", "Buchungstag", "Bu.-Tag"],
            ["Date", "Booking date", "Posted", "Date"]
        ),
        ["counterparty"] = (
            ["Auftraggeber/Empfänger", "Name", "Gegenkonto", "Zahlungspartner"],
            ["Counterparty", "Payee/Payer", "Name", "Party"]
        ),
        ["reference"] = (
            ["Verwendungszweck", "Buchungstext", "Text", "Vorgang"],
            ["Reference", "Details", "Description", "Text"]
        ),
        ["account"] = (
            ["Konto", "IBAN", "Kontonummer", "Konto-IBAN"],
            ["Account", "IBAN", "Account no.", "Account"]
        ),
        ["period"] = (
            ["Zeitraum", "Auszugszeitraum", "von – bis", "Abrechnungszeitraum"],
            ["Period", "Statement period", "From – to", "Period"]
        ),
        ["fee"] = (["Gage", "Honorar", "Vergütung", "Gage"], ["Fee", "Fee", "Remuneration", "Fee"]),
        ["premium"] = (
            ["Beitrag", "Jahresbeitrag", "Prämie", "Beitrag"],
            ["Premium", "Annual premium", "Premium", "Amount"]
        ),
        ["contribution"] = (
            ["Beitrag", "Monatsbeitrag", "Beitragshöhe", "Beitrag"],
            ["Contribution", "Monthly contribution", "Amount", "Contribution"]
        ),
        ["prepayment"] = (
            ["Vorauszahlung", "Vorauszahlungsbetrag", "Betrag je Quartal", "Vorauszahlung"],
            ["Prepayment", "Prepayment", "Amount per quarter", "Prepayment"]
        ),
        ["works"] = (
            ["Werk", "Titel", "Werktitel", "Werk / Titel"],
            ["Work", "Title", "Track", "Work"]
        ),
        ["uses"] = (
            ["Nutzungen", "Anzahl", "Nutzungen", "Menge"],
            ["Uses", "Count", "Plays", "Units"]
        ),
        ["per_use"] = (
            ["Punktwert", "je Nutzung", "Satz", "Wert"],
            ["Rate", "Per use", "Rate", "Value"]
        ),
        ["distribution"] = (
            ["Ausschüttung", "Auszahlungsbetrag", "Gesamtausschüttung", "Summe"],
            ["Distribution", "Payout", "Total payout", "Total"]
        ),
    };

    /// <summary>The label for <paramref name="key"/> in the document's language and variant.</summary>
    public static string Get(string key, LocaleStyle style)
    {
        if (!Vocabulary.TryGetValue(key, out var v))
        {
            throw new ArgumentException($"Unknown label: {key}", nameof(key));
        }

        var list = style.Language == "en" ? v.En : v.De;
        return list[style.LabelVariant % list.Length];
    }

    /// <summary>All label keys.</summary>
    public static IEnumerable<string> Keys => Vocabulary.Keys;

    /// <summary>The printed wording of a VAT treatment (empty when nothing is printed).</summary>
    public static string VatTreatment(PrintedVatTreatment t, LocaleStyle style)
    {
        // Wordings seen on real invoices (docs/research/german-musician-paperwork.md §1.3);
        // the issuer's label variant picks one, so an issuer always prints the same.
        string[] options = (t, style.Language == "en") switch
        {
            (PrintedVatTreatment.SmallBusinessNoVat, false) =>
            [
                "Gemäß § 19 UStG wird keine Umsatzsteuer berechnet.",
                "Kein Ausweis der Umsatzsteuer aufgrund der Kleinunternehmerregelung (§ 19 UStG).",
                "Steuerbefreit als Kleinunternehmer nach § 19 Abs. 1 UStG.",
                "Im ausgewiesenen Betrag ist gemäß § 19 UStG keine Umsatzsteuer enthalten.",
            ],
            (PrintedVatTreatment.SmallBusinessNoVat, true) =>
            [
                "No VAT charged (small business, § 19 UStG).",
                "Small business exemption under § 19 UStG: no VAT is charged.",
            ],
            (PrintedVatTreatment.ExemptTeaching, false) =>
            [
                "Umsatzsteuerfrei nach § 4 Nr. 21 UStG.",
                "Die Unterrichtsleistung ist gemäß § 4 Nr. 21 UStG von der Umsatzsteuer befreit.",
                "Steuerfreie Leistung gem. § 4 Nr. 21 a) bb) UStG.",
            ],
            (PrintedVatTreatment.ExemptTeaching, true) => ["VAT exempt under § 4 No. 21 UStG."],
            (PrintedVatTreatment.ExemptCultural, false) =>
            [
                "Umsatzsteuerfrei nach § 4 Nr. 20 UStG.",
                "Steuerfrei gemäß § 4 Nr. 20a UStG; die Bescheinigung der zuständigen Landesbehörde liegt vor.",
                "Die Leistung ist nach § 4 Nr. 20 a) UStG umsatzsteuerfrei (Bescheinigung anbei).",
            ],
            (PrintedVatTreatment.ExemptCultural, true) => ["VAT exempt under § 4 No. 20 UStG."],
            (PrintedVatTreatment.ExemptRent, false) =>
            [
                "Steuerfreie Vermietung gemäß § 4 Nr. 12 a UStG.",
                "Die Miete ist nach § 4 Nr. 12 UStG von der Umsatzsteuer befreit.",
                "Umsatzsteuerfrei nach § 4 Nr. 12 a) UStG (Vermietung von Räumen).",
            ],
            (PrintedVatTreatment.ExemptRent, true) => ["VAT exempt letting under § 4 No. 12 UStG."],
            (PrintedVatTreatment.ReverseCharge, false) =>
            [
                "Steuerschuldnerschaft des Leistungsempfängers (Reverse Charge).",
                "Steuerschuldnerschaft des Leistungsempfängers gemäß § 13b UStG.",
                "Reverse Charge – die Umsatzsteuer schuldet der Leistungsempfänger.",
            ],
            (PrintedVatTreatment.ReverseCharge, true) =>
            [
                "Reverse charge: VAT to be accounted for by the recipient.",
                "Reverse charge – recipient liable for VAT (Art. 196 VAT Directive).",
            ],
            (PrintedVatTreatment.InsuranceTax, false) =>
            [
                "Der Beitrag enthält Versicherungsteuer; keine Umsatzsteuer.",
            ],
            (PrintedVatTreatment.InsuranceTax, true) => ["Premium includes insurance tax; no VAT."],
            _ => [],
        };
        return options.Length == 0 ? "" : options[style.LabelVariant % options.Length];
    }

    /// <summary>The canonical key of a treatment, as stored in field values.</summary>
    public static string TreatmentKey(PrintedVatTreatment t) =>
        System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(t.ToString());
}

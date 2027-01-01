using System.Globalization;
using System.Text;
using System.Xml;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.Dataset;

/// <summary>
/// Writes UN/CEFACT Cross Industry Invoice XML following the EN 16931 data model in the
/// XRechnung CII syntax. Conformance is not claimed until the official XSD and Schematron
/// validate the files (DESIGN.md §6.9): every fixture is marked <c>unverified</c>.
/// </summary>
public static class CiiXml
{
    public const string Conformance = "unverified";

    private const string Rsm = "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private const string Ram =
        "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private const string Udt = "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";

    /// <summary>The XML of an invoice document spec (UTF-8 bytes, LF line endings).</summary>
    public static byte[] Write(DocumentSpec spec)
    {
        var t = spec.Transaction ?? throw new ArgumentException("No transaction.", nameof(spec));
        var settings = new XmlWriterSettings
        {
            Indent = true,
            IndentChars = "  ",
            NewLineChars = "\n",
            Encoding = new UTF8Encoding(false),
        };
        using var ms = new MemoryStream();
        using (var w = XmlWriter.Create(ms, settings))
        {
            w.WriteStartDocument();
            w.WriteStartElement("rsm", "CrossIndustryInvoice", Rsm);
            w.WriteAttributeString("xmlns", "ram", null, Ram);
            w.WriteAttributeString("xmlns", "udt", null, Udt);

            w.WriteStartElement("rsm", "ExchangedDocumentContext", Rsm);
            w.WriteStartElement("ram", "GuidelineSpecifiedDocumentContextParameter", Ram);
            w.WriteElementString(
                "ram",
                "ID",
                Ram,
                "urn:cen.eu:en16931:2017#compliant#urn:xeinkauf.de:kosit:xrechnung_3.0"
            );
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteStartElement("rsm", "ExchangedDocument", Rsm);
            w.WriteElementString("ram", "ID", Ram, spec.DocumentNumber ?? spec.Id);
            w.WriteElementString(
                "ram",
                "TypeCode",
                Ram,
                spec.Subtype switch
                {
                    // A self-billed credit note (Gutschrift) is 389; a supplier's credit note 381.
                    "credit_note" => "389",
                    Subtypes.CreditNoteIncoming => "381",
                    "cancellation" => "384",
                    _ => "380",
                }
            );
            Date(w, "IssueDateTime", spec.DocumentDate);
            w.WriteStartElement("ram", "IncludedNote", Ram);
            w.WriteElementString(
                "ram",
                "Content",
                Ram,
                "MUSTER · SYNTHETISCH – synthetic test document"
            );
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteStartElement("rsm", "SupplyChainTradeTransaction", Rsm);
            foreach (var l in t.Lines)
            {
                w.WriteStartElement("ram", "IncludedSupplyChainTradeLineItem", Ram);
                w.WriteStartElement("ram", "AssociatedDocumentLineDocument", Ram);
                w.WriteElementString(
                    "ram",
                    "LineID",
                    Ram,
                    l.Position.ToString(CultureInfo.InvariantCulture)
                );
                w.WriteEndElement();
                w.WriteStartElement("ram", "SpecifiedTradeProduct", Ram);
                w.WriteElementString("ram", "Name", Ram, l.Description);
                w.WriteEndElement();
                w.WriteStartElement("ram", "SpecifiedLineTradeAgreement", Ram);
                w.WriteStartElement("ram", "NetPriceProductTradePrice", Ram);
                w.WriteElementString(
                    "ram",
                    "ChargeAmount",
                    Ram,
                    Dec(l.UnitPrice * (1 - l.DiscountRate))
                );
                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteStartElement("ram", "SpecifiedLineTradeDelivery", Ram);
                w.WriteStartElement("ram", "BilledQuantity", Ram);
                w.WriteAttributeString("unitCode", UnitCode(l.Unit));
                w.WriteString(Dec(l.Quantity));
                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteStartElement("ram", "SpecifiedLineTradeSettlement", Ram);
                Tax(w, l.VatRate, t.PrintedVatTreatment, null, null);
                w.WriteStartElement("ram", "SpecifiedTradeSettlementLineMonetarySummation", Ram);
                w.WriteElementString("ram", "LineTotalAmount", Ram, Amount(l.LineTotal));
                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteEndElement();
            }

            w.WriteStartElement("ram", "ApplicableHeaderTradeAgreement", Ram);
            Party(w, "SellerTradeParty", spec.Issuer);
            Party(w, "BuyerTradeParty", spec.Recipient);
            w.WriteEndElement();

            w.WriteStartElement("ram", "ApplicableHeaderTradeDelivery", Ram);
            w.WriteStartElement("ram", "ActualDeliverySupplyChainEvent", Ram);
            Date(w, "OccurrenceDateTime", t.ServiceEnd);
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteStartElement("ram", "ApplicableHeaderTradeSettlement", Ram);
            if (spec.DocumentNumber is { } n)
            {
                w.WriteElementString("ram", "PaymentReference", Ram, n);
            }

            w.WriteElementString("ram", "InvoiceCurrencyCode", Ram, t.Currency.Code);
            if (spec.Issuer.Account is { } acct)
            {
                w.WriteStartElement("ram", "SpecifiedTradeSettlementPaymentMeans", Ram);
                w.WriteElementString("ram", "TypeCode", Ram, "58");
                w.WriteStartElement("ram", "PayeePartyCreditorFinancialAccount", Ram);
                w.WriteElementString("ram", "IBANID", Ram, acct.Iban);
                w.WriteEndElement();
                w.WriteEndElement();
            }

            foreach (var g in t.VatGroups)
            {
                Tax(w, g.Rate, t.PrintedVatTreatment, g.Vat, g.Net);
            }

            w.WriteStartElement("ram", "SpecifiedTradePaymentTerms", Ram);
            if (t.DueDate is { } due)
            {
                Date(w, "DueDateDateTime", due);
            }
            else
            {
                w.WriteElementString("ram", "Description", Ram, "Zahlbar sofort ohne Abzug");
            }

            w.WriteEndElement();
            var lineSum = Money.Sum(t.Lines.Select(l => l.LineTotal), t.Currency);
            w.WriteStartElement("ram", "SpecifiedTradeSettlementHeaderMonetarySummation", Ram);
            w.WriteElementString("ram", "LineTotalAmount", Ram, Amount(lineSum));
            if (lineSum != t.NetTotal)
            {
                w.WriteElementString(
                    "ram",
                    "AllowanceTotalAmount",
                    Ram,
                    Amount(lineSum - t.NetTotal)
                );
            }

            w.WriteElementString("ram", "TaxBasisTotalAmount", Ram, Amount(t.NetTotal));
            w.WriteStartElement("ram", "TaxTotalAmount", Ram);
            w.WriteAttributeString("currencyID", t.Currency.Code);
            w.WriteString(Amount(t.VatTotal));
            w.WriteEndElement();
            w.WriteElementString("ram", "GrandTotalAmount", Ram, Amount(t.GrossTotal));
            w.WriteElementString("ram", "DuePayableAmount", Ram, Amount(t.GrossTotal));
            w.WriteEndElement();
            w.WriteEndElement();

            w.WriteEndElement();
            w.WriteEndElement();
            w.WriteEndDocument();
        }

        var bytes = ms.ToArray();
        return bytes.Length > 0 && bytes[^1] == (byte)'\n' ? bytes : [.. bytes, (byte)'\n'];
    }

    /// <summary>The text values written to the XML, keyed by field path (expected values).</summary>
    public static Dictionary<string, string> VisibleValues(DocumentSpec spec)
    {
        var t = spec.Transaction!;
        var d = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["document_date"] = spec.DocumentDate.ToString(
                "yyyyMMdd",
                CultureInfo.InvariantCulture
            ),
            ["issuer_name"] = spec.Issuer.Name,
            ["recipient_name"] = spec.Recipient.Name,
            ["currency"] = t.Currency.Code,
            ["net_total"] = Amount(t.NetTotal),
            ["vat_total"] = Amount(t.VatTotal),
            ["gross_total"] = Amount(t.GrossTotal),
            ["service_period_end"] = t.ServiceEnd.ToString(
                "yyyyMMdd",
                CultureInfo.InvariantCulture
            ),
        };
        d["document_number"] = spec.DocumentNumber ?? spec.Id;
        if (spec.DocumentNumber is { } n)
        {
            d["payment_reference"] = n;
        }

        if (spec.Issuer.VatId is { } v)
        {
            d["issuer_vat_id"] = v;
        }

        if (spec.Issuer.Account is { } a)
        {
            d["issuer_iban"] = a.Iban;
        }

        if (t.DueDate is { } due)
        {
            d["due_date"] = due.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        }

        for (var i = 0; i < t.Lines.Count; i++)
        {
            var l = t.Lines[i];
            d[$"line_items[{i}].description"] = l.Description;
            d[$"line_items[{i}].quantity"] = Dec(l.Quantity);
            d[$"line_items[{i}].line_total"] = Amount(l.LineTotal);
        }

        return d;
    }

    private static void Party(XmlWriter w, string element, Party p)
    {
        w.WriteStartElement("ram", element, Ram);
        w.WriteElementString("ram", "Name", Ram, p.Name);
        w.WriteStartElement("ram", "PostalTradeAddress", Ram);
        w.WriteElementString("ram", "PostcodeCode", Ram, p.Address.PostalCode);
        w.WriteElementString("ram", "LineOne", Ram, $"{p.Address.Street} {p.Address.HouseNumber}");
        w.WriteElementString("ram", "CityName", Ram, p.Address.City);
        w.WriteElementString("ram", "CountryID", Ram, p.Address.CountryCode);
        w.WriteEndElement();
        if (p.Email is { } email)
        {
            w.WriteStartElement("ram", "URIUniversalCommunication", Ram);
            w.WriteStartElement("ram", "URIID", Ram);
            w.WriteAttributeString("schemeID", "EM");
            w.WriteString(email);
            w.WriteEndElement();
            w.WriteEndElement();
        }

        if (p.VatId is { } vat)
        {
            w.WriteStartElement("ram", "SpecifiedTaxRegistration", Ram);
            w.WriteStartElement("ram", "ID", Ram);
            w.WriteAttributeString("schemeID", "VA");
            w.WriteString(vat);
            w.WriteEndElement();
            w.WriteEndElement();
        }
        else if (p.TaxNumber is { } tn)
        {
            w.WriteStartElement("ram", "SpecifiedTaxRegistration", Ram);
            w.WriteStartElement("ram", "ID", Ram);
            w.WriteAttributeString("schemeID", "FC");
            w.WriteString(tn);
            w.WriteEndElement();
            w.WriteEndElement();
        }

        w.WriteEndElement();
    }

    private static void Tax(
        XmlWriter w,
        decimal rate,
        PrintedVatTreatment treatment,
        Money? vat,
        Money? basis
    )
    {
        w.WriteStartElement("ram", "ApplicableTradeTax", Ram);
        if (vat is { } v)
        {
            w.WriteElementString("ram", "CalculatedAmount", Ram, Amount(v));
        }

        w.WriteElementString("ram", "TypeCode", Ram, "VAT");
        var (category, reason) = treatment switch
        {
            PrintedVatTreatment.SmallBusinessNoVat => ("E", "Kleinunternehmer gemäß § 19 UStG"),
            PrintedVatTreatment.ExemptTeaching => ("E", "Steuerfrei gemäß § 4 Nr. 21 UStG"),
            PrintedVatTreatment.ExemptCultural => ("E", "Steuerfrei gemäß § 4 Nr. 20 UStG"),
            PrintedVatTreatment.ExemptRent => ("E", "Steuerfrei gemäß § 4 Nr. 12 UStG"),
            PrintedVatTreatment.ReverseCharge => ("AE", "Reverse Charge"),
            _ => (rate == 0 ? "Z" : "S", (string?)null),
        };
        if (vat is not null && reason is not null)
        {
            w.WriteElementString("ram", "ExemptionReason", Ram, reason);
        }

        if (basis is { } b)
        {
            w.WriteElementString("ram", "BasisAmount", Ram, Amount(b));
        }

        w.WriteElementString("ram", "CategoryCode", Ram, category);
        w.WriteElementString("ram", "RateApplicablePercent", Ram, Dec(rate * 100));
        w.WriteEndElement();
    }

    private static void Date(XmlWriter w, string element, DateOnly d)
    {
        w.WriteStartElement("ram", element, Ram);
        w.WriteStartElement("udt", "DateTimeString", Udt);
        w.WriteAttributeString("format", "102");
        w.WriteString(d.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        w.WriteEndElement();
        w.WriteEndElement();
    }

    private static string UnitCode(string unit) =>
        unit switch
        {
            "h" or "Std." => "HUR",
            "Tag" => "DAY",
            "Monat" => "MON",
            "km" => "KMT",
            "Nacht" => "DAY",
            _ => "C62",
        };

    public static string Amount(Money m) =>
        m.ToDecimal()
            .ToString(
                "F" + m.Currency.Exponent.ToString(CultureInfo.InvariantCulture),
                CultureInfo.InvariantCulture
            );

    private static string Dec(decimal v) => v.ToString("0.####", CultureInfo.InvariantCulture);
}

using System.Xml.Linq;
using MusicianTax.Schema;

namespace MusicianTax.Ingestion.EInvoices;

/// <summary>
/// Reads OASIS UBL 2.1 invoices and credit notes (the second syntax of XRechnung and
/// EN 16931) into <see cref="DocumentFields"/>, with the same field states as
/// <see cref="CiiReader"/>. Parse documents with <see cref="CiiReader.Load"/> (hardened).
/// No XSD or Schematron validation.
/// </summary>
public static class UblReader
{
    private const string InvoiceNs = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private const string CreditNoteNs = "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";
    private static readonly XNamespace Cac =
        "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
    private static readonly XNamespace Cbc =
        "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

    /// <summary>Read a UBL invoice or credit note. <paramref name="problems"/> receives values that could not be read.</summary>
    public static EInvoice Read(
        XDocument doc,
        EInvoiceSource source,
        string? attachmentName,
        List<string> problems
    )
    {
        var root = doc.Root ?? throw new IngestionException("The XML has no root element.");
        var credit = root.Name.NamespaceName == CreditNoteNs && root.Name.LocalName == "CreditNote";
        if (!credit && !(root.Name.NamespaceName == InvoiceNs && root.Name.LocalName == "Invoice"))
        {
            throw new IngestionException("The XML is not a UBL invoice or credit note.");
        }

        var currencyText = CiiReader.Text(root.Element(Cbc + "DocumentCurrencyCode"));
        Currency? currency = null;
        if (currencyText is not null)
        {
            currency = Currency.All.FirstOrDefault(c => c.Code == currencyText);
            if (currency is null)
            {
                problems.Add("The invoice currency is not supported.");
            }
        }

        var reader = new CiiReader.Reader(currency, problems);
        var seller = root.Element(Cac + "AccountingSupplierParty")?.Element(Cac + "Party");
        var buyer = root.Element(Cac + "AccountingCustomerParty")?.Element(Cac + "Party");
        var period = root.Element(Cac + "InvoicePeriod");
        var totals = root.Element(Cac + "LegalMonetaryTotal");
        var means = root.Elements(Cac + "PaymentMeans").ToList();

        var serviceEnd = reader.IsoDate(period?.Element(Cbc + "EndDate"), "service_period_end");
        if (serviceEnd is FieldValue<DateOnly>.Absent)
        {
            serviceEnd = reader.IsoDate(
                root.Element(Cac + "Delivery")?.Element(Cbc + "ActualDeliveryDate"),
                "service_period_end"
            );
        }

        // Invoices carry the due date at the root, credit notes in the payment means.
        var due = reader.IsoDate(root.Element(Cbc + "DueDate"), "due_date");
        if (due is FieldValue<DateOnly>.Absent)
        {
            due = reader.IsoDate(
                means
                    .Select(m => m.Element(Cbc + "PaymentDueDate"))
                    .FirstOrDefault(e => e is not null),
                "due_date"
            );
        }

        var lineName = credit ? "CreditNoteLine" : "InvoiceLine";
        var quantityName = credit ? "CreditedQuantity" : "InvoicedQuantity";
        var lines = root.Elements(Cac + lineName)
            .Select(
                (l, i) =>
                {
                    var path = $"line_items[{i}]";
                    var item = l.Element(Cac + "Item");
                    return new LineItemFields
                    {
                        Description = CiiReader.Reader.String(item?.Element(Cbc + "Name")),
                        Quantity = reader.Decimal(
                            l.Element(Cbc + quantityName),
                            path + ".quantity"
                        ),
                        UnitPrice = reader.Decimal(
                            l.Element(Cac + "Price")?.Element(Cbc + "PriceAmount"),
                            path + ".unit_price"
                        ),
                        VatRate = reader.Rate(
                            item?.Element(Cac + "ClassifiedTaxCategory")?.Element(Cbc + "Percent"),
                            path + ".vat_rate"
                        ),
                        LineTotal = reader.Money(
                            l.Element(Cbc + "LineExtensionAmount"),
                            path + ".line_total"
                        ),
                    };
                }
            )
            .ToList();

        // The tax total in the document currency (a second one may be in the accounting currency).
        var taxTotal = root.Elements(Cac + "TaxTotal")
            .FirstOrDefault(t =>
                (string?)t.Element(Cbc + "TaxAmount")?.Attribute("currencyID") is not { } c
                || c == currencyText
            );
        var vat = (taxTotal?.Elements(Cac + "TaxSubtotal") ?? [])
            .Select(
                (t, i) =>
                {
                    var path = $"vat_breakdown[{i}]";
                    return new VatGroupFields
                    {
                        Rate = reader.Rate(
                            t.Element(Cac + "TaxCategory")?.Element(Cbc + "Percent"),
                            path + ".rate"
                        ),
                        Net = reader.Money(t.Element(Cbc + "TaxableAmount"), path + ".net"),
                        Vat = reader.Money(t.Element(Cbc + "TaxAmount"), path + ".vat"),
                        Gross = FieldValue<Money>.AbsentValue,
                    };
                }
            )
            .ToList();

        var fields = new DocumentFields
        {
            DocumentNumber = CiiReader.Reader.String(root.Element(Cbc + "ID")),
            DocumentDate = reader.IsoDate(root.Element(Cbc + "IssueDate"), "document_date"),
            ServicePeriodStart = reader.IsoDate(
                period?.Element(Cbc + "StartDate"),
                "service_period_start"
            ),
            ServicePeriodEnd = serviceEnd,
            DueDate = due,
            IssuerName = CiiReader.Reader.String(PartyName(seller)),
            IssuerVatId = CiiReader.Reader.String(TaxId(seller, vat: true)),
            IssuerTaxNumber = CiiReader.Reader.String(TaxId(seller, vat: false)),
            IssuerIban = CiiReader.Reader.String(
                means
                    .Select(m => m.Element(Cac + "PayeeFinancialAccount")?.Element(Cbc + "ID"))
                    .FirstOrDefault(e => e is not null)
            ),
            RecipientName = CiiReader.Reader.String(PartyName(buyer)),
            Currency = currency is null
                ? FieldValue<string>.AbsentValue
                : new FieldValue<string>.Present(currency.Code, currencyText!, []),
            NetTotal = reader.Money(totals?.Element(Cbc + "TaxExclusiveAmount"), "net_total"),
            VatTotal = reader.Money(taxTotal?.Element(Cbc + "TaxAmount"), "vat_total"),
            GrossTotal = reader.Money(totals?.Element(Cbc + "TaxInclusiveAmount"), "gross_total"),
            PrintedVatTreatment = FieldValue<string>.AbsentValue,
            PaymentReference = CiiReader.Reader.String(
                means.Select(m => m.Element(Cbc + "PaymentID")).FirstOrDefault(e => e is not null)
            ),
            LineItems = lines,
            VatBreakdown = vat,
            AccountIban = FieldValue<string>.NotApplicableValue,
            OpeningBalance = FieldValue<Money>.NotApplicableValue,
            ClosingBalance = FieldValue<Money>.NotApplicableValue,
            StatementLines = [],
        };

        return new EInvoice
        {
            Source = source,
            Syntax = "ubl",
            AttachmentName = attachmentName,
            Profile = CiiReader.Text(root.Element(Cbc + "CustomizationID")),
            TypeCode = CiiReader.Text(
                root.Element(Cbc + (credit ? "CreditNoteTypeCode" : "InvoiceTypeCode"))
            ),
            Conformance = CiiReader.Conformance,
            Fields = fields,
        };
    }

    /// <summary>The legal name of a party (BT-27/BT-44), else its trading name.</summary>
    private static XElement? PartyName(XElement? party) =>
        party?.Element(Cac + "PartyLegalEntity")?.Element(Cbc + "RegistrationName")
        ?? party?.Element(Cac + "PartyName")?.Element(Cbc + "Name");

    /// <summary>The VAT ID (tax scheme <c>VAT</c>) or another tax registration (the tax number).</summary>
    private static XElement? TaxId(XElement? party, bool vat) =>
        party
            ?.Elements(Cac + "PartyTaxScheme")
            .Where(s =>
                ((string?)s.Element(Cac + "TaxScheme")?.Element(Cbc + "ID") == "VAT") == vat
            )
            .Select(s => s.Element(Cbc + "CompanyID"))
            .FirstOrDefault(e => e is not null);
}

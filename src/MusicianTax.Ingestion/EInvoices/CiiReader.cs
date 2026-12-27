using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using MusicianTax.Schema;

namespace MusicianTax.Ingestion.EInvoices;

/// <summary>
/// Reads UN/CEFACT Cross Industry Invoice XML (the syntax of XRechnung CII and of
/// ZUGFeRD/Factur-X) into <see cref="DocumentFields"/> (DESIGN.md §7.3.4). The reader is
/// hardened: no DTDs, no external resolution, a size limit. It does not validate against
/// XSD or Schematron.
/// </summary>
public static class CiiReader
{
    public const string Conformance = "unverified";

    private static readonly XNamespace Rsm =
        "urn:un:unece:uncefact:data:standard:CrossIndustryInvoice:100";
    private static readonly XNamespace Ram =
        "urn:un:unece:uncefact:data:standard:ReusableAggregateBusinessInformationEntity:100";
    private static readonly XNamespace Udt =
        "urn:un:unece:uncefact:data:standard:UnqualifiedDataType:100";

    private const string UblInvoice = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
    private const string UblCreditNote =
        "urn:oasis:names:specification:ubl:schema:xsd:CreditNote-2";

    /// <summary>What an XML file is.</summary>
    public enum XmlKind
    {
        Cii,
        Ubl,
        Other,
    }

    /// <summary>Parse XML safely. Throws <see cref="IngestionException"/> on malformed or oversized input.</summary>
    public static XDocument Load(byte[] xml, long maxBytes)
    {
        if (xml.Length > maxBytes)
        {
            throw new IngestionException($"The XML is larger than {maxBytes} bytes.");
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = maxBytes,
            MaxCharactersFromEntities = 0,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
        };
        try
        {
            using var stream = new MemoryStream(xml, writable: false);
            using var reader = XmlReader.Create(stream, settings);
            return XDocument.Load(reader, LoadOptions.None);
        }
        catch (XmlException e)
        {
            throw new IngestionException($"The XML is not well-formed (line {e.LineNumber}).", e);
        }
    }

    /// <summary>The kind of an XML document by its root element.</summary>
    public static XmlKind Kind(XDocument doc) =>
        doc.Root?.Name switch
        {
            { } n when n == Rsm + "CrossIndustryInvoice" => XmlKind.Cii,
            { } n when n.NamespaceName is UblInvoice or UblCreditNote => XmlKind.Ubl,
            _ => XmlKind.Other,
        };

    /// <summary>Read a CII document. <paramref name="problems"/> receives values that could not be read.</summary>
    public static EInvoice Read(
        XDocument doc,
        EInvoiceSource source,
        string? attachmentName,
        List<string> problems
    )
    {
        var root = doc.Root ?? throw new IngestionException("The XML has no root element.");
        if (Kind(doc) != XmlKind.Cii)
        {
            throw new IngestionException("The XML is not a Cross Industry Invoice.");
        }

        var context = root.Element(Rsm + "ExchangedDocumentContext");
        var header = root.Element(Rsm + "ExchangedDocument");
        var transaction = root.Element(Rsm + "SupplyChainTradeTransaction");
        var agreement = transaction?.Element(Ram + "ApplicableHeaderTradeAgreement");
        var delivery = transaction?.Element(Ram + "ApplicableHeaderTradeDelivery");
        var settlement = transaction?.Element(Ram + "ApplicableHeaderTradeSettlement");
        var seller = agreement?.Element(Ram + "SellerTradeParty");
        var buyer = agreement?.Element(Ram + "BuyerTradeParty");
        var summation = settlement?.Element(
            Ram + "SpecifiedTradeSettlementHeaderMonetarySummation"
        );
        var period = settlement?.Element(Ram + "BillingSpecifiedPeriod");

        var currencyText = Text(settlement?.Element(Ram + "InvoiceCurrencyCode"));
        Currency? currency = null;
        if (currencyText is not null)
        {
            currency = Currency.All.FirstOrDefault(c => c.Code == currencyText);
            if (currency is null)
            {
                problems.Add("The invoice currency is not supported.");
            }
        }

        var reader = new Reader(currency, problems);
        var serviceEnd = reader.Date(period?.Element(Ram + "EndDateTime"), "service_period_end");
        if (serviceEnd is FieldValue<DateOnly>.Absent)
        {
            serviceEnd = reader.Date(
                delivery
                    ?.Element(Ram + "ActualDeliverySupplyChainEvent")
                    ?.Element(Ram + "OccurrenceDateTime"),
                "service_period_end"
            );
        }

        var lines = (transaction?.Elements(Ram + "IncludedSupplyChainTradeLineItem") ?? [])
            .Select(
                (l, i) =>
                {
                    var path = $"line_items[{i}]";
                    var agreementL = l.Element(Ram + "SpecifiedLineTradeAgreement");
                    var settlementL = l.Element(Ram + "SpecifiedLineTradeSettlement");
                    return new LineItemFields
                    {
                        Description = Reader.String(
                            l.Element(Ram + "SpecifiedTradeProduct")?.Element(Ram + "Name")
                        ),
                        Quantity = reader.Decimal(
                            l.Element(Ram + "SpecifiedLineTradeDelivery")
                                ?.Element(Ram + "BilledQuantity"),
                            path + ".quantity"
                        ),
                        UnitPrice = reader.Decimal(
                            agreementL
                                ?.Element(Ram + "NetPriceProductTradePrice")
                                ?.Element(Ram + "ChargeAmount"),
                            path + ".unit_price"
                        ),
                        VatRate = reader.Rate(
                            settlementL
                                ?.Element(Ram + "ApplicableTradeTax")
                                ?.Element(Ram + "RateApplicablePercent"),
                            path + ".vat_rate"
                        ),
                        LineTotal = reader.Money(
                            settlementL
                                ?.Element(Ram + "SpecifiedTradeSettlementLineMonetarySummation")
                                ?.Element(Ram + "LineTotalAmount"),
                            path + ".line_total"
                        ),
                    };
                }
            )
            .ToList();

        var vat = (settlement?.Elements(Ram + "ApplicableTradeTax") ?? [])
            .Select(
                (t, i) =>
                {
                    var path = $"vat_breakdown[{i}]";
                    var net = reader.Money(t.Element(Ram + "BasisAmount"), path + ".net");
                    var tax = reader.Money(t.Element(Ram + "CalculatedAmount"), path + ".vat");
                    return new VatGroupFields
                    {
                        Rate = reader.Rate(
                            t.Element(Ram + "RateApplicablePercent"),
                            path + ".rate"
                        ),
                        Net = net,
                        Vat = tax,
                        Gross = FieldValue<Money>.AbsentValue,
                    };
                }
            )
            .ToList();

        var vatTotal = (summation?.Elements(Ram + "TaxTotalAmount") ?? [])
            .Where(e => (string?)e.Attribute("currencyID") is not { } c || c == currencyText)
            .FirstOrDefault();

        var fields = new DocumentFields
        {
            DocumentNumber = Reader.String(header?.Element(Ram + "ID")),
            DocumentDate = reader.Date(header?.Element(Ram + "IssueDateTime"), "document_date"),
            ServicePeriodStart = reader.Date(
                period?.Element(Ram + "StartDateTime"),
                "service_period_start"
            ),
            ServicePeriodEnd = serviceEnd,
            DueDate = reader.Date(
                settlement
                    ?.Element(Ram + "SpecifiedTradePaymentTerms")
                    ?.Element(Ram + "DueDateDateTime"),
                "due_date"
            ),
            IssuerName = Reader.String(seller?.Element(Ram + "Name")),
            IssuerVatId = Reader.String(TaxRegistration(seller, "VA")),
            IssuerTaxNumber = Reader.String(TaxRegistration(seller, "FC")),
            IssuerIban = Reader.String(
                settlement
                    ?.Elements(Ram + "SpecifiedTradeSettlementPaymentMeans")
                    .Select(m =>
                        m.Element(Ram + "PayeePartyCreditorFinancialAccount")
                            ?.Element(Ram + "IBANID")
                    )
                    .FirstOrDefault(e => e is not null)
            ),
            RecipientName = Reader.String(buyer?.Element(Ram + "Name")),
            Currency = currency is null
                ? FieldValue<string>.AbsentValue
                : new FieldValue<string>.Present(currency.Code, currencyText!, []),
            NetTotal = reader.Money(summation?.Element(Ram + "TaxBasisTotalAmount"), "net_total"),
            VatTotal = reader.Money(vatTotal, "vat_total"),
            GrossTotal = reader.Money(summation?.Element(Ram + "GrandTotalAmount"), "gross_total"),
            PrintedVatTreatment = FieldValue<string>.AbsentValue,
            PaymentReference = Reader.String(settlement?.Element(Ram + "PaymentReference")),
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
            Syntax = "cii",
            AttachmentName = attachmentName,
            Profile = Text(
                context
                    ?.Element(Ram + "GuidelineSpecifiedDocumentContextParameter")
                    ?.Element(Ram + "ID")
            ),
            TypeCode = Text(header?.Element(Ram + "TypeCode")),
            Conformance = Conformance,
            Fields = fields,
        };
    }

    private static XElement? TaxRegistration(XElement? party, string scheme) =>
        party
            ?.Elements(Ram + "SpecifiedTaxRegistration")
            .Select(r => r.Element(Ram + "ID"))
            .FirstOrDefault(id => (string?)id?.Attribute("schemeID") == scheme);

    internal static string? Text(XElement? e) =>
        e is null ? null
        : e.Value.Trim() is { Length: > 0 } t ? t
        : null;

    /// <summary>Converts element texts to field states.</summary>
    internal sealed class Reader(Currency? currency, List<string> problems)
    {
        private static FieldValue<T> Unreadable<T>(List<string> problems, string path)
        {
            problems.Add($"{path}: the XML value cannot be read.");
            return new FieldValue<T>.Illegible([], Visibility.Degraded);
        }

        public static FieldValue<string> String(XElement? e) =>
            Text(e) is { } t
                ? new FieldValue<string>.Present(t, t, [])
                : FieldValue<string>.AbsentValue;

        public FieldValue<DateOnly> Date(XElement? e, string path)
        {
            if (e is null)
            {
                return FieldValue<DateOnly>.AbsentValue;
            }

            var s = e.Element(Udt + "DateTimeString") ?? e;
            var t = Text(s);
            if (t is null)
            {
                return FieldValue<DateOnly>.AbsentValue;
            }

            var format = (string?)s.Attribute("format") ?? "102";
            return
                format == "102"
                && DateOnly.TryParseExact(
                    t,
                    "yyyyMMdd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var d
                )
                ? new FieldValue<DateOnly>.Present(d, t, [])
                : Unreadable<DateOnly>(problems, path);
        }

        /// <summary>A date as UBL writes it (<c>yyyy-MM-dd</c>).</summary>
        public FieldValue<DateOnly> IsoDate(XElement? e, string path)
        {
            var t = Text(e);
            if (t is null)
            {
                return FieldValue<DateOnly>.AbsentValue;
            }

            return DateOnly.TryParseExact(
                t,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var d
            )
                ? new FieldValue<DateOnly>.Present(d, t, [])
                : Unreadable<DateOnly>(problems, path);
        }

        public FieldValue<decimal> Decimal(XElement? e, string path)
        {
            var t = Text(e);
            if (t is null)
            {
                return FieldValue<decimal>.AbsentValue;
            }

            return ParseDecimal(t) is { } v
                ? new FieldValue<decimal>.Present(v, t, [])
                : Unreadable<decimal>(problems, path);
        }

        /// <summary>A percentage in the XML as a fraction (19 → 0.19).</summary>
        public FieldValue<decimal> Rate(XElement? e, string path) =>
            Decimal(e, path) switch
            {
                FieldValue<decimal>.Present p => new FieldValue<decimal>.Present(
                    p.Value / 100,
                    p.VisibleText,
                    []
                ),
                var other => other,
            };

        public FieldValue<Money> Money(XElement? e, string path)
        {
            var t = Text(e);
            if (t is null)
            {
                return FieldValue<Money>.AbsentValue;
            }

            if (currency is null || ParseDecimal(t) is not { } v)
            {
                return Unreadable<Money>(problems, path);
            }

            var minor = v * currency.MinorPerMajor;
            return minor == decimal.Truncate(minor) && Math.Abs(minor) < long.MaxValue
                ? new FieldValue<Money>.Present(new Money((long)minor, currency), t, [])
                : Unreadable<Money>(problems, path);
        }

        private static decimal? ParseDecimal(string t) =>
            decimal.TryParse(
                t,
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out var v
            )
                ? v
                : null;
    }
}

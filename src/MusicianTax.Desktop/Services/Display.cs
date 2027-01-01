using System.Globalization;
using MusicianTax.Desktop.Localization;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.Desktop.Services;

/// <summary>
/// How values are shown in the interface language (<see cref="Localizer.Current"/>), by the
/// patterns of its <see cref="LanguageFormat"/>: German <c>28.03.2026</c> and
/// <c>1.234,56 €</c>, English <c>28 Mar 2026</c> and <c>€1,234.56</c>. Fixed patterns, not
/// cultures: the product runs with invariant globalization (no ICU). In a right-to-left
/// language (Arabic) numbers, amounts, percentages and dates are left-to-right isolates
/// (<see cref="Localizer.LeftToRight"/>), so they read as on the German documents; the
/// German forms (<see cref="GermanAmount"/>, <see cref="GermanEur"/>) never are.
/// </summary>
public static class Display
{
    private static LanguageFormat Format => Localizer.Current.Language.Format;

    private static Texts T => Localizer.Current.T;

    /// <summary>Two decimals with the language's separators: <c>1.234,56</c> / <c>1,234.56</c>.</summary>
    public static string Amount(decimal value) => Localizer.LeftToRight(Number(value, Format));

    private static string Number(decimal value, LanguageFormat format)
    {
        var s = value.ToString("#,##0.00", CultureInfo.InvariantCulture);
        return s.Replace(",", "\u0001", StringComparison.Ordinal)
            .Replace(".", format.DecimalSeparator, StringComparison.Ordinal)
            .Replace("\u0001", format.GroupSeparator, StringComparison.Ordinal);
    }

    /// <summary><c>1.234,56</c> whatever the interface language (the German tax draft).</summary>
    public static string GermanAmount(decimal value) => Number(value, UiLanguages.German.Format);

    /// <summary><c>1.234,56 €</c> / <c>€1,234.56</c>; other currencies with their code.</summary>
    public static string Money(Money m) => Money(m.ToDecimal(), m.Currency.Code);

    public static string Money(decimal value, string currency)
    {
        var f = Format;
        var number = Number(Math.Abs(value), f);
        var inv = CultureInfo.InvariantCulture;
        var text =
            currency == "EUR"
                ? string.Format(inv, f.MoneyEur, number)
                : string.Format(inv, f.MoneyOther, number, currency);
        return Localizer.LeftToRight(value < 0 ? "-" + text : text);
    }

    /// <summary>Minor units of EUR, without the currency.</summary>
    public static string Eur(long minor) => Amount(minor / 100m);

    /// <summary>Minor units of EUR in German format (the German tax draft).</summary>
    public static string GermanEur(long minor) => GermanAmount(minor / 100m);

    /// <summary>A date by the language's pattern (<c>yyyy</c>, <c>MMM</c>, <c>MM</c>, <c>M</c>, <c>dd</c>, <c>d</c>).</summary>
    public static string Date(DateOnly d) => Localizer.LeftToRight(PlainDate(d));

    private static string PlainDate(DateOnly d)
    {
        var f = Format;
        var p = f.Date;
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < p.Length; )
        {
            var c = p[i];
            var run = 1;
            while (i + run < p.Length && p[i + run] == c)
            {
                run++;
            }

            var inv = CultureInfo.InvariantCulture;
            switch (c, run)
            {
                case ('y', _):
                    sb.Append(d.Year.ToString(inv));
                    break;
                case ('M', >= 3):
                    sb.Append(f.Months.Count == 12 ? f.Months[d.Month - 1] : d.Month.ToString(inv));
                    break;
                case ('M', 2):
                    sb.Append(d.Month.ToString("00", inv));
                    break;
                case ('M', 1):
                    sb.Append(d.Month.ToString(inv));
                    break;
                case ('d', >= 2):
                    sb.Append(d.Day.ToString("00", inv));
                    break;
                case ('d', 1):
                    sb.Append(d.Day.ToString(inv));
                    break;
                default:
                    sb.Append(c, run);
                    break;
            }

            i += run;
        }

        return sb.ToString();
    }

    /// <summary>A stored timestamp (ISO 8601, UTC) as date and time; unchanged if it does not parse.</summary>
    public static string Timestamp(string iso)
    {
        if (
            !DateTimeOffset.TryParse(
                iso,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var t
            )
        )
        {
            return iso;
        }

        return Localizer.LeftToRight(
            PlainDate(DateOnly.FromDateTime(t.UtcDateTime))
                + " "
                + t.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                + " UTC"
        );
    }

    /// <summary><c>42 %</c> in German, <c>42%</c> in English.</summary>
    public static string Percent(double p) =>
        Localizer.LeftToRight(
            string.Format(
                CultureInfo.InvariantCulture,
                Format.Percent,
                (p * 100).ToString("0", CultureInfo.InvariantCulture)
            )
        );

    /// <summary>A number with one decimal: <c>0,9</c> / <c>0.9</c>.</summary>
    public static string Decimal1(double value) =>
        Localizer.LeftToRight(
            value
                .ToString("0.0", CultureInfo.InvariantCulture)
                .Replace(".", Format.DecimalSeparator, StringComparison.Ordinal)
        );

    public static string Field(string key) =>
        key switch
        {
            "document_number" => T.FieldDocumentNumber,
            "document_date" => T.FieldDocumentDate,
            "service_period_start" => T.FieldServicePeriodStart,
            "service_period_end" => T.FieldServicePeriodEnd,
            "due_date" => T.FieldDueDate,
            "issuer_name" => T.FieldIssuerName,
            "issuer_vat_id" => T.FieldIssuerVatId,
            "issuer_tax_number" => T.FieldIssuerTaxNumber,
            "issuer_iban" => T.FieldIssuerIban,
            "recipient_name" => T.FieldRecipientName,
            "currency" => T.FieldCurrency,
            "net_total" => T.FieldNetTotal,
            "vat_total" => T.FieldVatTotal,
            "gross_total" => T.FieldGrossTotal,
            "printed_vat_treatment" => T.FieldPrintedVatTreatment,
            "payment_reference" => T.FieldPaymentReference,
            "account_iban" => T.FieldAccountIban,
            "opening_balance" => T.FieldOpeningBalance,
            "closing_balance" => T.FieldClosingBalance,
            _ => key.Replace('_', ' '),
        };

    /// <summary>A purpose such as <c>performance_fee</c> (<c>Purpose</c> in snake case).</summary>
    public static string Purpose(string purpose) =>
        purpose switch
        {
            "instrument" => T.PurposeInstrument,
            "accessories" => T.PurposeAccessories,
            "repair" => T.PurposeRepair,
            "sheet_music" => T.PurposeSheetMusic,
            "studio_rental" => T.PurposeStudioRental,
            "rehearsal_rental" => T.PurposeRehearsalRental,
            "travel" => T.PurposeTravel,
            "accommodation" => T.PurposeAccommodation,
            "teaching_income" => T.PurposeTeachingIncome,
            "performance_fee" => T.PurposePerformanceFee,
            "royalties" => T.PurposeRoyalties,
            "booking_commission" => T.PurposeBookingCommission,
            "software" => T.PurposeSoftware,
            "advertising" => T.PurposeAdvertising,
            "office" => T.PurposeOffice,
            "subcontractor" => T.PurposeSubcontractor,
            "insurance" => T.PurposeInsurance,
            "social_insurance" => T.PurposeSocialInsurance,
            "tax_office" => T.PurposeTaxOffice,
            "private" => T.PurposePrivate,
            "mixed" => T.PurposeMixed,
            "unknown" => T.PurposeUnknown,
            _ => purpose.Replace('_', ' '),
        };

    public static string Class(string cls) =>
        cls switch
        {
            "invoice" => T.ClassInvoice,
            "receipt" => T.ClassReceipt,
            "bank_statement" => T.ClassBankStatement,
            "contract" => T.ClassContract,
            "royalty_statement" => T.ClassRoyaltyStatement,
            "insurance" => T.ClassInsurance,
            "administrative" => T.ClassAdministrative,
            "unknown" => T.ClassUnknown,
            _ => cls.Replace('_', ' '),
        };

    public static string Subtype(string subtype) =>
        subtype switch
        {
            "invoice_incoming" => T.SubtypeInvoiceIncoming,
            "invoice_outgoing" => T.SubtypeInvoiceOutgoing,
            "credit_note_incoming" => T.SubtypeCreditNoteIncoming,
            "cancellation" => T.SubtypeCancellation,
            "credit_note" => T.SubtypeCreditNote,
            "till_receipt" => T.SubtypeTillReceipt,
            "hotel_folio" => T.SubtypeHotelFolio,
            "taxi_receipt" => T.SubtypeTaxiReceipt,
            "travel_ticket" => T.SubtypeTravelTicket,
            "performance_contract" => T.SubtypePerformanceContract,
            "teaching_agreement" => T.SubtypeTeachingAgreement,
            "account_statement" => T.SubtypeAccountStatement,
            "contribution_notice" => T.SubtypeContributionNotice,
            "distribution_statement" => T.SubtypeDistributionStatement,
            "premium_notice" => T.SubtypePremiumNotice,
            "policy_schedule" => T.SubtypePolicySchedule,
            _ => subtype.Replace('_', ' '),
        };

    /// <summary>A printed VAT statement (<see cref="PrintedVatTreatment"/> in snake case).</summary>
    public static string VatTreatment(string treatment) =>
        treatment switch
        {
            "standard" => T.VatStandard,
            "small_business_no_vat" => T.VatSmallBusinessNoVat,
            "exempt_teaching" => T.VatExemptTeaching,
            "exempt_cultural" => T.VatExemptCultural,
            "exempt_rent" => T.VatExemptRent,
            "reverse_charge" => T.VatReverseCharge,
            "not_stated" => T.VatNotStated,
            "insurance_tax" => T.VatInsuranceTax,
            _ => treatment.Replace('_', ' '),
        };

    /// <summary>
    /// A VAT rate of the tax draft (<c>TaxDraftBuilder</c>): <c>19%</c> and the other printed
    /// or inferred rates as they are, <c>mixed</c> and <c>unknown</c> in the interface language.
    /// </summary>
    public static string DraftRate(string rate) =>
        rate switch
        {
            "mixed" => T.DraftRateMixed,
            "unknown" => T.DraftRateUnknown,
            _ => rate,
        };

    /// <summary>The status of a tax mapping (<c>reviewed</c> or <c>unreviewed</c>).</summary>
    public static string MappingStatus(string status) =>
        status switch
        {
            "reviewed" => T.DraftMappingReviewed,
            "unreviewed" => T.DraftMappingUnreviewed,
            _ => status.Replace('_', ' '),
        };

    public static string Direction(string direction) =>
        direction switch
        {
            "income" => T.DirectionIncome,
            "expense" => T.DirectionExpense,
            _ => "",
        };

    public static string MatchKind(MusicianTax.Reconciliation.MatchKind kind) =>
        kind switch
        {
            MusicianTax.Reconciliation.MatchKind.OneToOne => T.MatchOneToOne,
            MusicianTax.Reconciliation.MatchKind.Partial => T.MatchPartial,
            MusicianTax.Reconciliation.MatchKind.Combined => T.MatchCombined,
            _ => kind.ToString(),
        };

    /// <summary>An audit action such as <c>corrected</c>.</summary>
    public static string AuditAction(string action) =>
        action switch
        {
            "added" => T.ActionAdded,
            "corrected" => T.ActionCorrected,
            "duplicate_ignored" => T.ActionDuplicateIgnored,
            "class_changed" => T.ActionClassChanged,
            "exported" => T.ActionExported,
            "backup" => T.ActionBackup,
            "restored" => T.ActionRestored,
            "migrated" => T.ActionMigrated,
            "profile_saved" => T.ActionProfileSaved,
            "profile_applied" => T.ActionProfileApplied,
            _ => action.Replace('_', ' '),
        };
}

/// <summary>Readable review reasons (from classification, extraction and checks) and tax-draft notes.</summary>
public static class Reasons
{
    private static Texts T => Localizer.Current.T;

    private static string F(string text, params object?[] args) => Localizer.Format(text, args);

    public static string Of(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        var colon = reason.IndexOf(':', StringComparison.Ordinal);
        var head = colon < 0 ? reason : reason[..colon];
        var arg = colon < 0 ? "" : reason[(colon + 1)..];
        return head switch
        {
            "no_profile" => T.ReasonNoProfile,
            "out_of_scope" => T.ReasonOutOfScope,
            "low_margin" => arg switch
            {
                "class" => T.ReasonUncertainClass,
                "subtype" => T.ReasonUncertainSubtype,
                "purpose" => T.ReasonUncertainPurpose,
                _ => F(T.ReasonUncertain, Display.Field(arg)),
            },
            "vat_statement" => F(T.ReasonVatStatement, Display.VatTreatment(arg)),
            "einvoice_discrepancies" => T.ReasonEInvoiceDiscrepancies,
            "einvoice_value_not_located" => F(T.ReasonEInvoiceNotLocated, Display.Field(arg)),
            "not_applicable_value_found" => F(T.ReasonNotApplicableFound, Display.Field(arg)),
            "low_score" => F(T.ReasonLowScore, Display.Field(arg)),
            "ambiguous" => F(T.ReasonAmbiguous, Display.Field(arg)),
            "illegible" => F(T.ReasonIllegible, Display.Field(arg)),
            "check" => F(T.ReasonCheckFailed, Check(arg)),
            "rate_from_row" => T.ReasonRateFromRow,
            "amount_from_balance" => T.ReasonAmountFromBalance,
            "mixed_use" => T.ReasonMixedUse,
            _ => reason.Replace('_', ' '),
        };
    }

    public static string Check(string name) =>
        name switch
        {
            "net_vat_gross" => T.CheckNetVatGross,
            "lines_sum" => T.CheckLinesSum,
            "line_product" => T.CheckLineProduct,
            "vat_statement" => T.CheckVatStatement,
            "vat_groups_sum" => T.CheckVatGroupsSum,
            "group_rate" => T.CheckGroupRate,
            "group_sum" => T.CheckGroupSum,
            "period_order" => T.CheckPeriodOrder,
            "currency" => T.CheckCurrency,
            "vat_rate" => T.CheckVatRate,
            "statement_balance" => T.CheckStatementBalance,
            _ => name.Replace('_', ' '),
        };

    /// <summary>Why the tax draft left a document out (the reasons of <c>TaxDraftBuilder</c>).</summary>
    public static string Exclusion(string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        const string same = "same transaction as ";
        const string year = "paid or dated in ";
        const string amountIn = "amount in ";
        const string position = "no position for ";
        return reason switch
        {
            _ when reason.StartsWith(same, StringComparison.Ordinal) => F(
                T.ExcludedSameTransaction,
                reason[same.Length..]
            ),
            "neither income nor expense" => T.ExcludedNeither,
            "not reviewed" => T.ExcludedNotReviewed,
            _ when reason.StartsWith("no payment found", StringComparison.Ordinal) =>
                T.ExcludedNoPayment,
            "no date" => T.ExcludedNoDate,
            _ when reason.StartsWith(year, StringComparison.Ordinal) => F(
                T.ExcludedOtherYear,
                reason[year.Length..]
            ),
            "no amount" => T.ExcludedNoAmount,
            _ when reason.StartsWith(amountIn, StringComparison.Ordinal) => F(
                T.ExcludedNoRate,
                reason[amountIn.Length..].Split(' ')[0]
            ),
            _ when reason.StartsWith("mixed or unknown purpose", StringComparison.Ordinal) =>
                T.ExcludedMixedPurpose,
            _ when reason.StartsWith("business share 0", StringComparison.Ordinal) =>
                T.ExcludedPrivateShare,
            _ when reason.StartsWith(position, StringComparison.Ordinal) => F(
                T.ExcludedNoPosition,
                Display.Purpose(reason[position.Length..])
            ),
            _ => reason,
        };
    }

    /// <summary>A warning of the tax draft.</summary>
    public static string Warning(string warning)
    {
        ArgumentNullException.ThrowIfNull(warning);
        const string noPosition = "line_no_position:";
        if (warning.StartsWith(noPosition, StringComparison.Ordinal))
        {
            var rest = warning[noPosition.Length..];
            var colon = rest.IndexOf(':', StringComparison.Ordinal);
            return colon < 0
                ? warning
                : F(T.WarningLineNoPosition, rest[..colon], Display.Purpose(rest[(colon + 1)..]));
        }

        const string share = "business_share:";
        if (warning.StartsWith(share, StringComparison.Ordinal))
        {
            var rest = warning[share.Length..];
            var colon = rest.LastIndexOf(':');
            if (
                colon > 0
                && int.TryParse(
                    rest[(colon + 1)..],
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var percent
                )
            )
            {
                return F(
                    percent < TaxDraftBuilder.MinBusinessSharePercent
                        ? T.WarningBusinessShareNoInputVat
                        : T.WarningBusinessShare,
                    rest[..colon],
                    Display.Percent(percent / 100.0)
                );
            }
        }

        return warning.StartsWith("vat_unknown:", StringComparison.Ordinal)
                ? F(T.WarningVatUnknown, warning["vat_unknown:".Length..])
            : warning.StartsWith("lines_mismatch:", StringComparison.Ordinal)
                ? F(T.WarningLinesMismatch, warning["lines_mismatch:".Length..])
            : warning.StartsWith("mapping_unreviewed", StringComparison.Ordinal)
                ? T.WarningMappingUnreviewed
            : warning;
    }
}

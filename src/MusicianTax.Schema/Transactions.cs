namespace MusicianTax.Schema;

/// <summary>The economic direction from the musician's point of view.</summary>
public enum Direction
{
    Income,
    Expense,
    Neutral,
}

/// <summary>The business purpose of a transaction.</summary>
public enum Purpose
{
    Instrument,
    Accessories,
    Repair,
    SheetMusic,
    StudioRental,
    RehearsalRental,
    Travel,
    Accommodation,
    TeachingIncome,
    PerformanceFee,
    Royalties,
    BookingCommission,
    Software,
    Advertising,

    /// <summary>Phone, internet, office supplies and postage.</summary>
    Office,
    Subcontractor,
    Insurance,
    SocialInsurance,
    TaxOffice,
    Private,
    Mixed,
    Unknown,
}

/// <summary>Whether printed unit prices exclude (invoice) or include (receipt) VAT.</summary>
public enum PricingMode
{
    Net,
    Gross,
}

/// <summary>A line of goods or services.</summary>
/// <param name="Position">1-based position.</param>
/// <param name="Description">What was sold.</param>
/// <param name="Quantity">The quantity, with an explicit scale.</param>
/// <param name="Unit">The unit (<c>Stk.</c>, <c>h</c>, …).</param>
/// <param name="UnitPrice">The price per unit in major units (net or gross depending on the pricing mode).</param>
/// <param name="VatRate">The VAT rate as a fraction (0.19).</param>
/// <param name="DiscountRate">A line discount as a fraction (0.1), or 0.</param>
/// <param name="LineTotal">Quantity × unit price − discount, rounded to minor units (net or gross).</param>
public sealed record LineItem(
    int Position,
    string Description,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    decimal VatRate,
    decimal DiscountRate,
    Money LineTotal
);

/// <summary>The totals of one VAT rate.</summary>
public sealed record VatGroup(decimal Rate, Money Net, Money Vat, Money Gross);

/// <summary>What a document states about VAT. This is never a claim about legal correctness.</summary>
public enum PrintedVatTreatment
{
    /// <summary>VAT is shown with one or more rates.</summary>
    Standard,

    /// <summary>Small-business wording, no VAT shown (§ 19 UStG).</summary>
    SmallBusinessNoVat,

    /// <summary>Exempt teaching wording (§ 4 Nr. 21 UStG).</summary>
    ExemptTeaching,

    /// <summary>Exempt cultural wording (§ 4 Nr. 20 UStG).</summary>
    ExemptCultural,

    /// <summary>Exempt letting of rooms (§ 4 Nr. 12 UStG), such as a rented rehearsal room.</summary>
    ExemptRent,

    /// <summary>Reverse-charge wording (tax liability of the recipient).</summary>
    ReverseCharge,

    /// <summary>The document says nothing about VAT.</summary>
    NotStated,

    /// <summary>Insurance tax instead of VAT.</summary>
    InsuranceTax,
}

/// <summary>Transaction truth: what happened economically.</summary>
public sealed record EconomicTransaction
{
    public string SchemaVersion { get; init; } = SchemaVersions.Transaction;

    public required string Id { get; init; }

    public required string WorldId { get; init; }

    public required Direction Direction { get; init; }

    public required string CounterpartyId { get; init; }

    public required Purpose Purpose { get; init; }

    public required Currency Currency { get; init; }

    public required PricingMode PricingMode { get; init; }

    public required IReadOnlyList<LineItem> Lines { get; init; }

    /// <summary>A discount on the whole document as a fraction (0.03), or 0.</summary>
    public decimal DocumentDiscountRate { get; init; }

    public required IReadOnlyList<VatGroup> VatGroups { get; init; }

    public required Money NetTotal { get; init; }

    public required Money VatTotal { get; init; }

    public required Money GrossTotal { get; init; }

    public required DateOnly DocumentDate { get; init; }

    public required DateOnly ServiceStart { get; init; }

    public required DateOnly ServiceEnd { get; init; }

    public DateOnly? DueDate { get; init; }

    public required RoundingPolicy Rounding { get; init; }

    public required PrintedVatTreatment PrintedVatTreatment { get; init; }

    /// <summary>The legal tax treatment: <c>unknown</c> unless a scenario defines it.</summary>
    public string TaxTreatment { get; init; } = "unknown";

    /// <summary>Set when <see cref="TaxTreatment"/> comes from a scenario assumption.</summary>
    public bool ScenarioAssumption { get; init; }

    /// <summary>The issuer's number for this transaction (invoice number), if any.</summary>
    public string? Number { get; init; }

    /// <summary>The share of private use as a fraction (0 for purely business).</summary>
    public decimal PrivateShare { get; init; }

    /// <summary>Reasons why a human must review this transaction.</summary>
    public IReadOnlyList<string> ReviewRequired { get; init; } = [];

    /// <summary>For cancellations and credit notes: the transaction they correct.</summary>
    public string? CorrectsTransactionId { get; init; }

    /// <summary>Documents that should exist for this transaction (document subtypes).</summary>
    public IReadOnlyList<string> ExpectedDocuments { get; init; } = [];

    /// <summary>Documents that were actually generated (document IDs).</summary>
    public IReadOnlyList<string> GeneratedDocuments { get; init; } = [];

    /// <summary>A short free-text note of the scenario (for humans).</summary>
    public string? Note { get; init; }
}

/// <summary>The kind of a payment event.</summary>
public enum PaymentKind
{
    OnTime,
    Delayed,
    Partial,
    Combined,
    Overpayment,
    Refund,
    Cancellation,
    Unpaid,
    WrittenOff,
    Cash,
}

/// <summary>How much of a payment goes to one transaction.</summary>
public sealed record PaymentAllocation(string TransactionId, Money Amount);

/// <summary>A movement of money (or the explicit absence of one).</summary>
public sealed record PaymentEvent
{
    public string SchemaVersion { get; init; } = SchemaVersions.Payment;

    public required string Id { get; init; }

    public required string WorldId { get; init; }

    public required PaymentKind Kind { get; init; }

    /// <summary>The booking date; null for unpaid and written-off events.</summary>
    public DateOnly? Date { get; init; }

    /// <summary>The signed amount from the musician's account view: positive is money in.</summary>
    public required Money Amount { get; init; }

    public required IReadOnlyList<PaymentAllocation> Allocations { get; init; }

    /// <summary>
    /// For a payment in a foreign currency booked on the musician's EUR account: the EUR
    /// amount on the statement (signed like <see cref="Amount"/>). Null otherwise.
    /// </summary>
    public Money? BookedAmount { get; init; }

    /// <summary>The musician's account; null for cash and non-payments.</summary>
    public string? AccountIban { get; init; }

    public required string CounterpartyId { get; init; }

    /// <summary>The remittance information as it appears on the statement.</summary>
    public string Reference { get; init; } = "";

    /// <summary>Whether this payment is a private (non-business) movement.</summary>
    public bool Private { get; init; }
}

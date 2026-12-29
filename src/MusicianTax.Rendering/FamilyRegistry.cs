using MusicianTax.Rendering.Families;

namespace MusicianTax.Rendering;

/// <summary>All layout families by name.</summary>
public static class FamilyRegistry
{
    private static readonly Dictionary<string, ILayoutFamily> ByName = Create();

    public static IReadOnlyCollection<string> Names => ByName.Keys;

    public static bool Has(string name) => ByName.ContainsKey(name);

    public static ILayoutFamily Get(string name) =>
        ByName.TryGetValue(name, out var f)
            ? f
            : throw new KeyNotFoundException($"No layout family named {name}.");

    private static Dictionary<string, ILayoutFamily> Create()
    {
        ILayoutFamily[] all =
        [
            new InvoiceDin5008(),
            new InvoiceSidebar(),
            new InvoiceTwoColumn(),
            new InvoiceTableHeavy(),
            new InvoiceMinimal(),
            new InvoiceEnglish(),
            new ReceiptThermal(),
            new ReceiptFolio(),
            new ReceiptQuittung(),
            new StatementList(),
            new StatementBoxed(),
            new StatementCompact(),
            new ReceiptA4Paid(),
            new ReceiptTicket(),
            new ReceiptOnline(),
            new StatementBlocks(),
            new StatementExport(),
            new ContractProse(),
            new ContractNumbered(),
            new ContractForm(),
            new RoyaltyLandscape(),
            new RoyaltyPortrait(),
            new RoyaltySummary(),
            new InsuranceLetter(),
            new InsuranceSchedule(),
            new InsuranceNotice(),
            new AdminNotice(),
            new AdminContribution(),
            new AdminLetter(),
            new UnknownFlyer(),
            new UnknownSetlist(),
            new UnknownRecipe(),
            new UnknownNewsletter(),
            new UnknownPrivateLetter(),
            new UnknownProgram(),
            new UnknownRehearsalPlan(),
            new UnknownTechRider(),
            new UnknownMenu(),
            new UnknownGearList(),
        ];
        return all.ToDictionary(f => f.Name, StringComparer.Ordinal);
    }
}

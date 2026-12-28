using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>
/// The shared supplier pool: suppliers exist across worlds, each with a fixed house style.
/// The pool is partitioned into seen and held-out suppliers before any world is generated.
/// </summary>
public sealed class SupplierPool
{
    private SupplierPool(
        IReadOnlyList<Party> suppliers,
        IReadOnlyList<string> heldOutFamilies,
        IReadOnlyList<string> validationFamilies
    )
    {
        Suppliers = suppliers;
        HeldOutFamilies = heldOutFamilies;
        ValidationFamilies = validationFamilies;
    }

    /// <summary>Families held out from training for validation and calibration.</summary>
    public IReadOnlyList<string> ValidationFamilies { get; }

    public IReadOnlyList<Party> Suppliers { get; }

    public IReadOnlyList<string> HeldOutFamilies { get; }

    public IEnumerable<Party> Seen => Suppliers.Where(s => !s.HeldOut);

    public IEnumerable<Party> HeldOut => Suppliers.Where(s => s.HeldOut);

    /// <summary>Build the pool for a configuration.</summary>
    public static SupplierPool Build(SynthesisConfig config)
    {
        var heldOutFamilies = Families.ChooseHeldOut(config.FamiliesSeed);
        var validationFamilies = Families.ChooseValidationHeldOut(config.FamiliesSeed);
        var heldOutSet = heldOutFamilies
            .Concat(validationFamilies)
            .ToHashSet(StringComparer.Ordinal);
        var suppliers = new List<Party>();
        for (var i = 0; i < config.SupplierPoolSize; i++)
        {
            var rng = Rng.For(config.Seed, $"suppliers/{i}");
            // Make sure every category exists in both partitions.
            var (category, _, issuesReceipts, _) =
                i < Pools.SupplierCategories.Count * 2
                    ? Pools.SupplierCategories[i % Pools.SupplierCategories.Count]
                    : rng.Weighted([.. Pools.SupplierCategories.Select(c => (c, c.Weight))]);
            var heldOut =
                i < Pools.SupplierCategories.Count * 2
                    ? i >= Pools.SupplierCategories.Count
                    : rng.Chance(config.HeldOutSupplierShare);
            var foreign = category == "software_vendor" && rng.Chance(0.6);
            var country = foreign ? rng.Pick(["GB", "CH", "US"]) : "DE";
            var language = foreign ? "en" : "de";
            var name = Identities.CompanyName(rng, category, foreign);
            var classes = issuesReceipts
                ? new[] { DocumentClass.Receipt, DocumentClass.Invoice }
                : [DocumentClass.Invoice];
            var smallBusiness =
                !foreign
                && category is "repair_workshop" or "rehearsal_room" or "print_shop"
                && rng.Chance(0.3);
            suppliers.Add(
                new Party
                {
                    Id = StableId.Derive(
                        "pty",
                        config.Seed,
                        SynthesisConfig.GeneratorMajor,
                        $"suppliers/{i}"
                    ),
                    Kind = PartyKind.Supplier,
                    Name = name,
                    Category = category,
                    Address = foreign
                        ? Identities.ForeignAddress(rng, country)
                        : Identities.Address(rng),
                    Email = Identities.Email(rng, name, person: false),
                    Phone = foreign ? null : Identities.Phone(rng),
                    Website = "www." + Identities.Slug(name) + ".example",
                    VatId = foreign || smallBusiness ? null : Identities.VatId(rng),
                    TaxNumber = smallBusiness ? Identities.TaxNumber(rng) : null,
                    Account = foreign ? null : Identities.Account(rng, name),
                    SmallBusiness = smallBusiness,
                    Style = Identities.Style(rng, language, classes, heldOutSet, monospace: false),
                    HeldOut = heldOut,
                }
            );
        }

        return new SupplierPool(suppliers, heldOutFamilies, validationFamilies);
    }

    /// <summary>The currency a supplier bills in.</summary>
    public static Currency CurrencyOf(Party supplier) =>
        supplier.Address.CountryCode switch
        {
            "GB" => Currency.Gbp,
            "CH" => Currency.Chf,
            "US" => Currency.Usd,
            _ => Currency.Eur,
        };
}

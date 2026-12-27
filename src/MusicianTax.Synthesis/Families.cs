using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>
/// The layout families per document class. Each is implemented as an independent class in
/// MusicianTax.Rendering; the names here are the contract between both assemblies.
/// </summary>
public static class Families
{
    public static readonly IReadOnlyDictionary<DocumentClass, IReadOnlyList<string>> ByClass =
        new Dictionary<DocumentClass, IReadOnlyList<string>>
        {
            [DocumentClass.Invoice] =
            [
                "invoice_din5008",
                "invoice_sidebar",
                "invoice_two_column",
                "invoice_table_heavy",
                "invoice_minimal",
                "invoice_english",
            ],
            [DocumentClass.Receipt] = ["receipt_thermal", "receipt_folio", "receipt_quittung"],
            [DocumentClass.BankStatement] =
            [
                "statement_list",
                "statement_boxed",
                "statement_compact",
            ],
            [DocumentClass.Contract] = ["contract_prose", "contract_numbered", "contract_form"],
            [DocumentClass.RoyaltyStatement] =
            [
                "royalty_landscape",
                "royalty_portrait",
                "royalty_summary",
            ],
            [DocumentClass.Insurance] =
            [
                "insurance_letter",
                "insurance_schedule",
                "insurance_notice",
            ],
            [DocumentClass.Administrative] = ["admin_notice", "admin_contribution", "admin_letter"],
            [DocumentClass.Unknown] =
            [
                "unknown_flyer",
                "unknown_setlist",
                "unknown_recipe",
                "unknown_newsletter",
                "unknown_private_letter",
            ],
        };

    /// <summary>Every family name, sorted.</summary>
    public static IReadOnlyList<string> All { get; } =
    [.. ByClass.Values.SelectMany(f => f).Order(StringComparer.Ordinal)];

    /// <summary>The class of a family.</summary>
    public static DocumentClass ClassOf(string family) =>
        ByClass.Single(kv => kv.Value.Contains(family)).Key;

    /// <summary>
    /// A second held-out family, for validation and calibration only, for every class with at
    /// least five families (so at least three remain for training).
    /// </summary>
    public static IReadOnlyList<string> ChooseValidationHeldOut(ulong seed)
    {
        var test = ChooseHeldOut(seed).ToHashSet(StringComparer.Ordinal);
        var rng = Rng.For(seed, "families/validation_held_out");
        return
        [
            .. ByClass
                .Where(kv => kv.Value.Count >= 5 && kv.Key != DocumentClass.Unknown)
                .OrderBy(kv => kv.Key)
                .Select(kv => rng.Pick([.. kv.Value.Where(f => !test.Contains(f))]))
                .Order(StringComparer.Ordinal),
        ];
    }

    /// <summary>One held-out family per class that has at least three, chosen from the seed.</summary>
    public static IReadOnlyList<string> ChooseHeldOut(ulong seed)
    {
        var rng = Rng.For(seed, "families/held_out");
        return
        [
            .. ByClass
                .Where(kv => kv.Value.Count >= 3 && kv.Key != DocumentClass.Unknown)
                .OrderBy(kv => kv.Key)
                .Select(kv => rng.Pick(kv.Value))
                .Order(StringComparer.Ordinal),
        ];
    }
}

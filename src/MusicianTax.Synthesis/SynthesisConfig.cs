using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>The configuration of a synthetic dataset (<c>configs/synthesis/*.json</c>).</summary>
public sealed record SynthesisConfig
{
    /// <summary>The generator's major version: part of every stable ID.</summary>
    public const int GeneratorMajor = 2;

    /// <summary>The full generator version written into <c>dataset.json</c>.</summary>
    public const string GeneratorVersion = "2.3.0";

    public required string Name { get; init; }

    public ulong Seed { get; init; } = 20261226;

    public int TaxYear { get; init; } = 2026;

    /// <summary>Approximate number of documents per split. Worlds are added until reached.</summary>
    public required IReadOnlyDictionary<string, int> SplitDocumentTargets { get; init; }

    public int DocumentsPerWorldMin { get; init; } = 30;

    public int DocumentsPerWorldMax { get; init; } = 50;

    /// <summary>Unknown documents per unknown world.</summary>
    public int UnknownDocumentsPerWorld { get; init; } = 10;

    /// <summary>Share of document instances that are degraded scan variants of a clean parent.</summary>
    public double DegradedShare { get; init; } = 0.25;

    /// <summary>Share of document instances that are clean raster-only variants.</summary>
    public double RasterShare { get; init; } = 0.10;

    /// <summary>Share of document instances with native and raster pages.</summary>
    public double MixedShare { get; init; } = 0.05;

    /// <summary>Share of invoices that come with CII XML (half pure XML, half hybrid PDF).</summary>
    public double XmlShare { get; init; } = 0.08;

    /// <summary>Share of documents with a deliberate hard case.</summary>
    public double HardCaseShare { get; init; } = 0.08;

    /// <summary>
    /// Share of small-business invoices that print VAT anyway, next to their "no VAT" note
    /// (deliberately inconsistent; research §9.2 proposes 1–2 % of outgoing invoices).
    /// </summary>
    public double VatDespiteExemptionShare { get; init; } = 0.03;

    /// <summary>
    /// Extra share of invoices and receipts with VAT that print a wrong VAT amount
    /// (deliberately inconsistent, so the constraint checks have conflicts to find).
    /// Drawn before the general hard cases; 0 draws nothing.
    /// </summary>
    public double VatMismatchShare { get; init; }

    /// <summary>
    /// Weight of supplier credit notes among invoices, next to 55 for incoming invoices
    /// (research §9.3: refunds and credit notes are about 3 % of incoming documents). Each
    /// comes with the original invoice. 0 draws none (generator 2.0 behaviour).
    /// </summary>
    public double SupplierCreditNoteWeight { get; init; }

    /// <summary>
    /// Share of monthly rehearsal-room invoices from landlords (not small businesses) that let
    /// the room VAT-free under § 4 Nr. 12 UStG. 0 draws none (generator 2.0 behaviour).
    /// </summary>
    public double RentExemptShare { get; init; }

    /// <summary>
    /// Extra train documents in variety worlds (generator 2.2, D36), planned after every
    /// split so that all other worlds stay the same. Variety worlds print receipts and bank
    /// statements mostly in the variety families (<see cref="Families.VarietyByClass"/>) and
    /// let every issuer mix layouts. 0 plans none (generator 2.1 behaviour).
    /// </summary>
    public int VarietyTrainDocuments { get; init; }

    /// <summary>
    /// Extra out-of-scope documents in unknown-only worlds of the calibration split
    /// (generator 2.3, D41), in the kinds of <see cref="Families.TuningUnknown"/>, which
    /// <c>test_unknown</c> never uses. They are planned after the variety worlds, so all other
    /// worlds stay the same. 0 plans none (generator 2.2 behaviour).
    /// </summary>
    public int CalibrationUnknownDocuments { get; init; }

    /// <summary>
    /// The seed that chooses the held-out layout families, if not <see cref="Seed"/>. A new
    /// corpus keeps the held-out families of an older one with it (corpus-v4 keeps corpus-v3's).
    /// </summary>
    public ulong? HeldOutFamiliesSeed { get; init; }

    /// <summary>The seed that chooses the held-out layout families.</summary>
    public ulong FamiliesSeed => HeldOutFamiliesSeed ?? Seed;

    /// <summary>Share of training worlds whose issuers print in mixed layout families.</summary>
    public double MixedLayoutTrainShare { get; init; }

    public int SupplierPoolSize { get; init; } = 80;

    public double HeldOutSupplierShare { get; init; } = 0.25;

    /// <summary>Share of unknown documents mixed into training worlds (0 for strict OOD).</summary>
    public double UnknownInTrainingShare { get; init; }

    /// <summary>Keep the severe degradation tier out of train/validation/calibration.</summary>
    public bool HoldOutSevereFromTraining { get; init; }

    /// <summary>Raster resolution of page images.</summary>
    public int Dpi { get; init; } = 150;

    /// <summary>Also write clean/degraded page PNGs under <c>pages/</c>.</summary>
    public bool WritePagePngs { get; init; }

    /// <summary>Force at least one document of every class, family and kind (fixture sets).</summary>
    public bool EnsureCoverage { get; init; }

    /// <summary>Load a configuration file.</summary>
    public static SynthesisConfig Load(string path) => Json.Read<SynthesisConfig>(path);
}

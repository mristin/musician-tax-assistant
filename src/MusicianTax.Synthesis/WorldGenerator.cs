using System.Globalization;
using MusicianTax.Schema;

namespace MusicianTax.Synthesis;

/// <summary>
/// Generates a <see cref="World"/>: musician, counterparties, transactions, payments and
/// the document plan. Ground truth flows downwards from the transactions; nothing is ever
/// read back from rendered files.
/// </summary>
public sealed class WorldGenerator
{
    /// <summary>Class shares of clean documents (DESIGN.md §6.13).</summary>
    public static readonly IReadOnlyList<(DocumentClass Class, double Share)> ClassShares =
    [
        (DocumentClass.Invoice, 0.375),
        (DocumentClass.Receipt, 0.25),
        (DocumentClass.BankStatement, 0.125),
        (DocumentClass.Contract, 0.0625),
        (DocumentClass.RoyaltyStatement, 0.0625),
        (DocumentClass.Insurance, 0.0625),
        (DocumentClass.Administrative, 0.0625),
    ];

    private readonly SynthesisConfig _config;
    private readonly SupplierPool _pool;

    /// <summary>Test and validation families: never an issuer's house style.</summary>
    private readonly HashSet<string> _heldOutFamilies;
    private readonly HashSet<string> _testFamilies;
    private readonly HashSet<string> _validationFamilies;

    public WorldGenerator(SynthesisConfig config, SupplierPool pool)
    {
        _config = config;
        _pool = pool;
        _testFamilies = pool.HeldOutFamilies.ToHashSet(StringComparer.Ordinal);
        _validationFamilies = pool.ValidationFamilies.ToHashSet(StringComparer.Ordinal);
        _heldOutFamilies = [.. _testFamilies, .. _validationFamilies];
        RateSet = SyntheticRates.For(config.Seed, config.TaxYear);
        _rates = new ExchangeRateTable(RateSet);
    }

    private readonly ExchangeRateTable _rates;

    /// <summary>The fictional exchange rates foreign payments are booked at.</summary>
    public ExchangeRateSet RateSet { get; }

    private ulong Seed => _config.Seed;

    private string Id(string prefix, string path) =>
        StableId.Derive(prefix, Seed, SynthesisConfig.GeneratorMajor, path);

    /// <summary>Generate the world with index <paramref name="index"/> for <paramref name="split"/>.</summary>
    /// <param name="index">The world index (part of every ID of the world).</param>
    /// <param name="split">The split the world belongs to.</param>
    /// <param name="variety">A variety world of the train split (D36).</param>
    /// <param name="tuningUnknown">
    /// An unknown-only world of the calibration split, in the tuning kinds (D41).
    /// </param>
    public World Generate(int index, string split, bool variety = false, bool tuningUnknown = false)
    {
        var ctx = new Context(this, index, split, variety && split == Splits.Train);
        if (tuningUnknown)
        {
            return ctx.BuildUnknown(Families.TuningUnknown);
        }

        return split == Splits.TestUnknown ? ctx.BuildUnknown(TestUnknownFamilies) : ctx.Build();
    }

    /// <summary>The out-of-scope families of <c>test_unknown</c> (and of the training share).</summary>
    private static readonly IReadOnlyList<string> TestUnknownFamilies = Families.ByClass[
        DocumentClass.Unknown
    ];

    /// <summary>The state of generating one world.</summary>
    private sealed class Context
    {
        private readonly WorldGenerator _g;
        private readonly string _path;
        private readonly Rng _rng;
        private readonly List<Party> _parties = [];
        private readonly List<EconomicTransaction> _txns = [];
        private readonly List<PaymentEvent> _payments = [];
        private readonly List<DocumentSpec> _docs = [];
        private readonly Dictionary<string, Party> _byId = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _numberSeq = new(StringComparer.Ordinal);
        private readonly int _year;
        private int _txnCounter;
        private int _payCounter;
        private int _docCounter;
        private int _partyCounter;
        private bool _englishCovered;
        private bool _certificate20;
        private Party? _foreignClient;
        private bool _unknownOnly;

        public Context(WorldGenerator g, int index, string split, bool variety)
        {
            _g = g;
            Index = index;
            Split = split;
            Variety = variety;
            _path = $"world/{index}";
            _rng = Rng.For(g.Seed, _path);
            _year = g._config.TaxYear;
            WorldId = g.Id("wld", _path);
            Musician = null!;
            Profile = "";
        }

        public int Index { get; }

        public string Split { get; }

        /// <summary>A variety world: variety layout families and mixed layouts (D36).</summary>
        public bool Variety { get; }

        public string WorldId { get; }

        public Party Musician { get; private set; }

        public string Profile { get; private set; }

        private BankAccount BusinessAccount => Musician.Account!;

        private bool UseHeldOutFamilies => Splits.UsesHeldOutFamilies(Split);

        /// <summary>All validation-unseen worlds and every second calibration world.</summary>
        private bool UseValidationFamilies =>
            Split == Splits.ValidationUnseenTemplate
            || (Split == Splits.Calibration && Index % 2 == 1);

        /// <summary>
        /// Training worlds whose issuers do not keep one house layout: the same issuer prints in
        /// several families, so a model cannot lean on issuer-specific cues (edge cases, D27).
        /// </summary>
        private bool MixedLayouts =>
            Variety
            || (
                Split == Splits.Train
                && Rng.For(_g.Seed, _path + "/edge").Chance(_g._config.MixedLayoutTrainShare)
            );

        // ---- Build ------------------------------------------------------------------------

        public World Build()
        {
            CreateMusician();
            var budget = _rng.Between(
                _g._config.DocumentsPerWorldMin,
                _g._config.DocumentsPerWorldMax
            );
            var variantShare =
                _g._config.DegradedShare + _g._config.RasterShare + _g._config.MixedShare;
            var baseCount = Math.Max(
                1,
                (int)Math.Round(budget * (1 - variantShare), MidpointRounding.ToEven)
            );
            var counts = ClassCounts(baseCount);

            var suppliers = PickSuppliers();
            var organizers = CreateLocal(PartyKind.Organizer, _rng.Between(3, 6));
            var students = CreatePersons(PartyKind.Student, _rng.Between(2, 6));
            var schools = CreateLocal(PartyKind.School, _rng.Between(0, 2));
            var agency = _rng.Chance(0.5) ? CreateLocal(PartyKind.BookingAgency, 1)[0] : null;
            var platform = _rng.Chance(0.4) ? CreateLocal(PartyKind.StreamingPlatform, 1)[0] : null;
            var society = CreateLocal(PartyKind.RoyaltySociety, 1)[0];
            var insurer = CreateLocal(PartyKind.Insurer, 1)[0];
            var ksk = CreateLocal(PartyKind.SocialInsuranceOffice, 1)[0];
            var taxOffice = CreateLocal(PartyKind.TaxOffice, 1)[0];
            var bank = CreateBank();

            PlanInvoices(
                counts[DocumentClass.Invoice],
                suppliers,
                organizers,
                students,
                schools,
                agency,
                platform
            );
            PlanReceipts(counts[DocumentClass.Receipt], suppliers);
            PlanContracts(counts[DocumentClass.Contract], organizers, schools);
            PlanRoyalties(counts[DocumentClass.RoyaltyStatement], society, platform);
            PlanInsurance(counts[DocumentClass.Insurance], insurer);
            PlanAdministrative(counts[DocumentClass.Administrative], ksk, taxOffice);
            PlanUndocumented(suppliers);
            PlanPrivate();
            if (_g._config.UnknownInTrainingShare > 0 && Split == Splits.Train)
            {
                var n = (int)
                    Math.Round(
                        baseCount * _g._config.UnknownInTrainingShare,
                        MidpointRounding.ToEven
                    );
                PlanUnknown(n, TestUnknownFamilies);
            }

            PlanStatements(counts[DocumentClass.BankStatement], bank);

            var docs = _docs.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
            var variants = PlanVariants(docs, budget - docs.Count);
            return Finish(docs, variants);
        }

        public World BuildUnknown(IReadOnlyList<string> families)
        {
            _unknownOnly = true;
            CreateMusician();
            PlanUnknown(_g._config.UnknownDocumentsPerWorld, families);
            var docs = _docs.OrderBy(d => d.Id, StringComparer.Ordinal).ToList();
            var variants = PlanVariants(
                docs,
                (int)Math.Round(docs.Count * 0.3, MidpointRounding.ToEven)
            );
            return Finish(docs, variants);
        }

        private World Finish(List<DocumentSpec> docs, List<VariantSpec> variants)
        {
            // Record which documents were generated for each transaction.
            var generated = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var d in docs)
            {
                foreach (var t in d.TransactionIds)
                {
                    if (!generated.TryGetValue(t, out var list))
                    {
                        generated[t] = list = [];
                    }

                    list.Add(d.Id);
                }
            }

            var txns = _txns
                .Select(t =>
                    t with
                    {
                        GeneratedDocuments = generated.TryGetValue(t.Id, out var l)
                            ? [.. l.Order(StringComparer.Ordinal)]
                            : [],
                    }
                )
                .OrderBy(t => t.Id, StringComparer.Ordinal)
                .ToList();
            var byId = txns.ToDictionary(t => t.Id, StringComparer.Ordinal);
            docs =
            [
                .. docs.Select(d =>
                    d with
                    {
                        Transaction = d.Transaction is { } t ? byId[t.Id] : null,
                    }
                ),
            ];

            return new World
            {
                Id = WorldId,
                Index = Index,
                Split = Split,
                UnknownOnly = Split == Splits.TestUnknown || _unknownOnly,
                Musician = Musician,
                Parties = [.. _parties.OrderBy(p => p.Id, StringComparer.Ordinal)],
                Transactions = txns,
                Payments = [.. _payments.OrderBy(p => p.Id, StringComparer.Ordinal)],
                Documents = docs,
                Variants = [.. variants.OrderBy(v => v.Id, StringComparer.Ordinal)],
            };
        }

        private Dictionary<DocumentClass, int> ClassCounts(int baseCount)
        {
            var counts = new Dictionary<DocumentClass, int>();
            var remaining = baseCount;
            foreach (var (c, share) in ClassShares)
            {
                var n = (int)Math.Floor(baseCount * share);
                if (_g._config.EnsureCoverage || baseCount >= 8)
                {
                    n = Math.Max(1, n);
                }

                counts[c] = n;
                remaining -= n;
            }

            // Hand out the remainder by share, deterministically.
            var order = ClassShares.Select(s => s.Class).ToList();
            var k = 0;
            while (remaining > 0)
            {
                counts[order[k % 3]]++;
                remaining--;
                k++;
            }

            while (remaining < 0)
            {
                var c = order.First(x => counts[x] > 1);
                counts[c]--;
                remaining++;
            }

            return counts;
        }

        // ---- Parties ----------------------------------------------------------------------

        private void CreateMusician()
        {
            var rng = _rng.Child("musician");
            var name = Identities.PersonName(rng);
            var instrument = rng.Pick(Pools.Instruments);
            var genre = rng.Pick(Pools.Genres);
            // About two thirds of self-employed musicians are small businesses (§ 19 UStG);
            // docs/research/german-musician-paperwork.md §9.1.
            var smallBusiness = rng.Chance(0.65);
            Profile = $"{instrument}, {genre}";
            var id = _g.Id("pty", $"{_path}/musician");
            var classes = new[] { DocumentClass.Invoice };
            Musician = new Party
            {
                Id = id,
                WorldId = WorldId,
                Kind = PartyKind.Musician,
                Name = name,
                Category = Identities.Slug(instrument + "-" + genre),
                Address = Identities.Address(rng),
                Email = Identities.Email(rng, name, person: true),
                Phone = Identities.Phone(rng),
                Website = rng.Chance(0.5)
                    ? "www." + Identities.Slug(name) + "-musik.example"
                    : null,
                VatId = smallBusiness || rng.Chance(0.5) ? null : Identities.VatId(rng),
                TaxNumber = Identities.TaxNumber(rng),
                Account = Identities.Account(rng, name),
                SmallBusiness = smallBusiness,
                Style = Identities.Style(rng, "de", classes, HeldOutForWorld()),
            };
            Add(Musician);
            _certificate20 = !smallBusiness && rng.Chance(0.1);
        }

        /// <summary>The families a world-local issuer must not use as its own style.</summary>
        private HashSet<string> HeldOutForWorld() => _g._heldOutFamilies;

        private void Add(Party p)
        {
            _parties.Add(p);
            _byId[p.Id] = p;
        }

        private List<Party> PickSuppliers()
        {
            var pool = (
                Splits.UsesHeldOutSuppliers(Split) ? _g._pool.HeldOut : _g._pool.Seen
            ).ToList();
            var rng = _rng.Child("suppliers");
            // Make sure every supplier category is available, then add a few more.
            var picked = new List<Party>();
            foreach (
                var group in pool.GroupBy(s => s.Category)
                    .OrderBy(g => g.Key, StringComparer.Ordinal)
            )
            {
                picked.Add(rng.Pick(group.ToList()));
            }

            foreach (var extra in rng.Sample(pool, Math.Min(pool.Count, rng.Between(2, 6))))
            {
                if (!picked.Contains(extra))
                {
                    picked.Add(extra);
                }
            }

            foreach (var s in picked)
            {
                Add(s);
            }

            return picked;
        }

        private List<Party> CreateLocal(PartyKind kind, int count)
        {
            var list = new List<Party>();
            for (var i = 0; i < count; i++)
            {
                var path = $"{_path}/party/{_partyCounter++}";
                var rng = Rng.For(_g.Seed, path);
                var (name, category, issues) = kind switch
                {
                    PartyKind.Organizer => (
                        OrganizerName(rng),
                        "organizer",
                        new[] { DocumentClass.Contract, DocumentClass.Invoice }
                    ),
                    PartyKind.School => (
                        rng.Chance(0.5)
                            ? "Musikschule " + rng.Pick(Pools.Cities).City + " e.V."
                            : Identities.CompanyName(rng, "school", false),
                        "school",
                        [DocumentClass.Contract]
                    ),
                    PartyKind.BookingAgency => (
                        Identities.CompanyName(rng, "booking", false),
                        "booking",
                        [DocumentClass.Invoice]
                    ),
                    PartyKind.StreamingPlatform => (
                        Identities.CompanyName(rng, "software_vendor", true),
                        "streaming",
                        [DocumentClass.Invoice, DocumentClass.RoyaltyStatement]
                    ),
                    PartyKind.RoyaltySociety => (
                        rng.Pick([
                            "Verwertungsgesellschaft Tonkunst (fiktiv)",
                            "Gesellschaft für Aufführungsrechte Nord (fiktiv)",
                            "Musikrechte-Verwertung Süd (fiktiv)",
                        ]),
                        "royalty_society",
                        [DocumentClass.RoyaltyStatement]
                    ),
                    PartyKind.Insurer => (
                        rng.Pick(["Instrumenten", "Kultur", "Bühnen", "Klangwerk"])
                            + rng.Pick(["versicherung", "schutz", "-Assekuranz"])
                            + " "
                            + rng.Pick(["AG", "VVaG", "GmbH"]),
                        "insurer",
                        [DocumentClass.Insurance]
                    ),
                    PartyKind.SocialInsuranceOffice => (
                        rng.Pick([
                            "Künstler-Sozialversicherungsstelle (fiktiv)",
                            "Sozialkasse für Kulturberufe (fiktiv)",
                        ]),
                        "social_insurance",
                        [DocumentClass.Administrative]
                    ),
                    PartyKind.TaxOffice => (
                        "Steuerverwaltung – Dienststelle " + Musician.Address.City + " (fiktiv)",
                        "tax_office",
                        [DocumentClass.Administrative]
                    ),
                    _ => (
                        Identities.CompanyName(rng, "other", false),
                        "other",
                        Array.Empty<DocumentClass>()
                    ),
                };
                if (Pools.IsDenied(name))
                {
                    name = Identities.CompanyName(rng, category, false);
                }

                var foreign = kind == PartyKind.StreamingPlatform;
                var p = new Party
                {
                    Id = _g.Id("pty", path),
                    WorldId = WorldId,
                    Kind = kind,
                    Name = name,
                    Category = category,
                    Address = foreign
                        ? Identities.ForeignAddress(rng, rng.Pick(["GB", "CH", "US"]))
                        : Identities.Address(rng),
                    Email = Identities.Email(rng, name, person: false),
                    Phone = foreign ? null : Identities.Phone(rng),
                    VatId =
                        kind is PartyKind.Organizer or PartyKind.BookingAgency or PartyKind.Insurer
                        && rng.Chance(0.8)
                            ? Identities.VatId(rng)
                            : null,
                    TaxNumber = kind is PartyKind.School ? Identities.TaxNumber(rng) : null,
                    Account = foreign ? null : Identities.Account(rng, name),
                    Style = Identities.Style(rng, foreign ? "en" : "de", issues, HeldOutForWorld()),
                };
                Add(p);
                list.Add(p);
            }

            return list;
        }

        private static string OrganizerName(Rng rng) =>
            rng.NextInt(3) switch
            {
                0 => rng.Pick(Pools.Venues) + " " + rng.Pick(Pools.Cities).City + " gGmbH",
                1 => "Kulturverein "
                    + rng.Pick(Pools.Streets)
                        .Replace("straße", "", StringComparison.Ordinal)
                        .Replace("weg", "", StringComparison.Ordinal)
                    + " e.V.",
                _ => Identities.CompanyName(rng, "organizer", false),
            };

        private List<Party> CreatePersons(PartyKind kind, int count)
        {
            var list = new List<Party>();
            for (var i = 0; i < count; i++)
            {
                var path = $"{_path}/party/{_partyCounter++}";
                var rng = Rng.For(_g.Seed, path);
                var name = Identities.PersonName(rng);
                var p = new Party
                {
                    Id = _g.Id("pty", path),
                    WorldId = WorldId,
                    Kind = kind,
                    Name = name,
                    Address = Identities.Address(rng),
                    Email = Identities.Email(rng, name, person: true),
                    Account = Identities.Account(rng, name),
                };
                Add(p);
                list.Add(p);
            }

            return list;
        }

        private Party CreateBank()
        {
            var acct = BusinessAccount;
            var path = $"{_path}/party/{_partyCounter++}";
            var rng = Rng.For(_g.Seed, path);
            var p = new Party
            {
                Id = _g.Id("pty", path),
                WorldId = WorldId,
                Kind = PartyKind.Bank,
                Name = acct.BankName,
                Category = "bank",
                Address = Identities.Address(rng),
                Phone = Identities.Phone(rng),
                Style = Identities.Style(
                    rng,
                    "de",
                    [DocumentClass.BankStatement],
                    HeldOutForWorld()
                ),
            };
            Add(p);
            return p;
        }

        // ---- Dates and numbers ------------------------------------------------------------

        private DateOnly RandomDate(Rng rng, int fromDay = 0, int toDay = 364)
        {
            var start = new DateOnly(_year, 1, 1);
            var max = DateTime.IsLeapYear(_year) ? 365 : 364;
            return start.AddDays(Math.Clamp(rng.Between(fromDay, toDay), 0, max));
        }

        private DateOnly YearEnd => new(_year, 12, 31);

        private DateOnly Clamp(DateOnly d) => d > YearEnd ? YearEnd : d;

        private string NextNumber(Party issuer, Rng rng)
        {
            var seq = _numberSeq.TryGetValue(issuer.Id, out var s) ? s + 1 : rng.Between(1, 900);
            _numberSeq[issuer.Id] = seq;
            var style = (issuer.Style?.LogoSeed ?? 0) % 5;
            var y = _year.ToString(CultureInfo.InvariantCulture);
            return style switch
            {
                0 => $"RE-{y}-{seq:0000}",
                1 => $"{y}{seq:00000}",
                2 => $"R{seq + 10000:000000}",
                3 => $"{y[2..]}/{seq:000}",
                _ => $"INV-{seq + 1000:00000}",
            };
        }

        private string FamilyFor(Party issuer, DocumentClass c, Rng rng)
        {
            var all = Families.ByClass[c];
            if (UseHeldOutFamilies || UseValidationFamilies)
            {
                var set = UseHeldOutFamilies ? _g._testFamilies : _g._validationFamilies;
                var held = all.Where(set.Contains).ToList();
                if (held.Count > 0)
                {
                    return held[0];
                }
            }

            // Variety worlds draw from their own stream, so other worlds are unchanged.
            if (Variety && Families.VarietyByClass.TryGetValue(c, out var extra))
            {
                var vrng = rng.Child("variety");
                return vrng.Chance(0.7)
                    ? vrng.Pick(extra)
                    : vrng.Pick([.. all.Where(x => !_g._heldOutFamilies.Contains(x))]);
            }

            if (MixedLayouts && rng.Chance(0.5))
            {
                return rng.Pick([.. all.Where(x => !_g._heldOutFamilies.Contains(x))]);
            }

            if (issuer.Style?.Families.TryGetValue(Identities.ClassKey(c), out var f) == true)
            {
                return f;
            }

            return rng.Pick([.. all.Where(x => !_g._heldOutFamilies.Contains(x))]);
        }

        // ---- Transactions -----------------------------------------------------------------

        private EconomicTransaction MakeTxn(
            Direction direction,
            Party counterparty,
            Purpose purpose,
            Currency currency,
            PricingMode pricing,
            IReadOnlyList<LineInput> lines,
            DateOnly docDate,
            DateOnly serviceStart,
            DateOnly serviceEnd,
            PrintedVatTreatment treatment,
            Rng rng,
            string? number = null,
            decimal docDiscount = 0m,
            DateOnly? due = null,
            IReadOnlyList<string>? expected = null,
            string? corrects = null,
            decimal privateShare = 0m,
            IReadOnlyList<string>? review = null,
            string? note = null
        )
        {
            var path = $"{_path}/txn/{_txnCounter++}";
            var multiRate = lines.Select(l => l.VatRate).Distinct().Count() > 1;
            var level = rng.Weighted<RoundingLevel>(
                multiRate
                    ? [(RoundingLevel.PerVatGroup, 3), (RoundingLevel.PerLine, 1)]
                    :
                    [
                        (RoundingLevel.PerVatGroup, 3),
                        (RoundingLevel.PerLine, 1),
                        (RoundingLevel.PerDocument, 1),
                    ]
            );
            var rounding = new RoundingPolicy(
                rng.Chance(0.85) ? RoundingMode.HalfUp : RoundingMode.HalfEven,
                level
            );
            var totals = TransactionMath.Compute(lines, pricing, rounding, currency, docDiscount);
            var reviewReasons = new List<string>(review ?? []);
            if (privateShare > 0)
            {
                reviewReasons.Add("mixed_private_use");
            }

            if (purpose is Purpose.Private)
            {
                reviewReasons.Add("private");
            }

            var t = new EconomicTransaction
            {
                Id = _g.Id("txn", path),
                WorldId = WorldId,
                Direction = direction,
                CounterpartyId = counterparty.Id,
                Purpose = purpose,
                Currency = currency,
                PricingMode = pricing,
                Lines = totals.Lines,
                DocumentDiscountRate = docDiscount,
                VatGroups = totals.VatGroups,
                NetTotal = totals.Net,
                VatTotal = totals.Vat,
                GrossTotal = totals.Gross,
                DocumentDate = docDate,
                ServiceStart = serviceStart,
                ServiceEnd = serviceEnd,
                DueDate = due,
                Rounding = rounding,
                PrintedVatTreatment = treatment,
                Number = number,
                PrivateShare = privateShare,
                ReviewRequired = [.. reviewReasons.Distinct().Order(StringComparer.Ordinal)],
                CorrectsTransactionId = corrects,
                ExpectedDocuments = expected ?? [],
                Note = note,
            };
            _txns.Add(t);
            return t;
        }

        private static decimal Qty(Rng rng, string unit) =>
            unit switch
            {
                "h" => rng.Pick([1m, 1.5m, 2m, 2.5m, 3m, 4m, 0.75m]),
                "Stk." or "Satz" or "Pkg." or "Paar" or "Fl." => rng.Weighted<decimal>([
                    (1m, 6),
                    (2m, 2),
                    (3m, 1),
                    (5m, 0.5),
                ]),
                "Nacht" or "Tag" => rng.Between(1, 4),
                _ => 1m,
            };

        private static List<LineInput> CatalogueLines(
            Rng rng,
            string category,
            int count,
            bool zeroVat,
            decimal discountChance = 0.1m
        )
        {
            var items = Pools.Catalogue[category];
            var lines = new List<LineInput>();
            foreach (
                var (desc, min, max, rate, unit) in rng.Sample(items, Math.Min(count, items.Count))
            )
            {
                var discount =
                    rng.NextDouble() < (double)discountChance ? rng.Pick([0.05m, 0.1m, 0.15m]) : 0m;
                lines.Add(
                    new LineInput(
                        desc,
                        Qty(rng, unit),
                        unit,
                        rng.Price(min, max),
                        zeroVat ? 0m : rate,
                        discount
                    )
                );
            }

            return lines;
        }

        private void PlanInvoices(
            int count,
            List<Party> suppliers,
            List<Party> organizers,
            List<Party> students,
            List<Party> schools,
            Party? agency,
            Party? platform
        )
        {
            var invoiceSuppliers = suppliers
                .Where(s => s.Category is not ("taxi" or "travel" or "fuel_station"))
                .ToList();
            for (var i = 0; i < count; i++)
            {
                var rng = _rng.Child($"invoice/{i}");
                string[] forced =
                    _g._config.SupplierCreditNoteWeight > 0
                        ?
                        [
                            "invoice_incoming",
                            "invoice_outgoing",
                            "credit_note",
                            "cancellation",
                            Subtypes.CreditNoteIncoming,
                        ]
                        : ["invoice_incoming", "invoice_outgoing", "credit_note", "cancellation"];
                var forceKind = _g._config.EnsureCoverage && i < forced.Length ? i : -1;
                var kind =
                    forceKind >= 0
                        ? forced[forceKind]
                        : rng.Weighted<string>([
                            ("invoice_incoming", 55),
                            ("invoice_outgoing", 35),
                            ("credit_note", agency is null && platform is null ? 0 : 4),
                            ("cancellation", 3),
                            ("deposit", 3),
                            (Subtypes.CreditNoteIncoming, _g._config.SupplierCreditNoteWeight),
                        ]);
                if (kind == "credit_note" && agency is null && platform is null)
                {
                    kind = "invoice_outgoing";
                }

                switch (kind)
                {
                    case "invoice_incoming":
                        // Generator 2.1: rent comes monthly, so rehearsal rooms bill more often
                        // (research §9.3: about 5 % of incoming documents).
                        IncomingInvoice(
                            rng,
                            _g._config.RentExemptShare > 0
                                ? rng.Weighted<Party>([
                                    .. invoiceSuppliers.Select(x =>
                                        (x, x.Category == "rehearsal_room" ? 2.0 : 1.0)
                                    ),
                                ])
                                : rng.Pick(invoiceSuppliers)
                        );
                        break;
                    case "invoice_outgoing":
                        OutgoingInvoice(
                            rng,
                            organizers,
                            students,
                            schools,
                            forceXml: _g._config.EnsureCoverage && i == 1
                        );
                        break;
                    case "credit_note":
                        CreditNote(rng, (agency ?? platform)!);
                        break;
                    case "deposit":
                        DepositGig(rng, organizers);
                        break;
                    case Subtypes.CreditNoteIncoming:
                        SupplierCreditNote(rng, invoiceSuppliers);
                        break;
                    default:
                        Cancellation(rng, organizers);
                        break;
                }
            }

            CombineTransfers();
        }

        /// <param name="rng"></param>
        /// <param name="supplier"></param>        /// <param name="original">
        /// The invoice is the original of a supplier credit note: paid on time, in EUR, all
        /// business, without hard cases or XML.
        /// </param>
        private EconomicTransaction IncomingInvoice(Rng rng, Party supplier, bool original = false)
        {
            var currency = SupplierPool.CurrencyOf(supplier);
            var foreign = currency != Currency.Eur;
            // A small business that prints VAT anyway (deliberately inconsistent, § 14c UStG).
            var vatDespite =
                supplier.SmallBusiness
                && !foreign
                && !original
                && rng.Chance(_g._config.VatDespiteExemptionShare);
            var lines = CatalogueLines(
                rng,
                supplier.Category!,
                rng.Weighted<int>([(1, 3), (2, 3), (3, 2), (5, 1), (8, 0.5), (14, 0.4)]),
                zeroVat: (supplier.SmallBusiness && !vatDespite) || foreign
            );
            if (lines.Count >= 6 && Pools.Catalogue[supplier.Category!].Count < lines.Count)
            {
                lines = [.. lines];
            }

            var date = RandomDate(rng, 5, original ? 320 : 355);
            var serviceStart = rng.Chance(0.7) ? date : date.AddDays(-rng.Between(1, 20));
            // A landlord lets the rehearsal room VAT-free (§ 4 Nr. 12 a UStG) unless it opts
            // to tax under § 9 (research §3: about 60 % exempt, 80–300 EUR a month).
            var rentExempt =
                _g._config.RentExemptShare > 0
                && supplier.Category == "rehearsal_room"
                && !supplier.SmallBusiness
                && !foreign
                && !vatDespite
                && rng.Child("rent").Chance(_g._config.RentExemptShare);
            if (rentExempt)
            {
                var rent = rng.Child("rent/lines");
                var month = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{Formatter.GermanMonth(date.Month)} {date.Year}"
                );
                lines =
                [
                    new LineInput(
                        rent.Pick(["Miete Proberaum", "Proberaummiete", "Raummiete"]) + " " + month,
                        1,
                        "Monat",
                        rent.Price(80, 300),
                        0m,
                        0m
                    ),
                ];
                if (rent.Chance(0.4))
                {
                    lines.Add(
                        new LineInput(
                            "Nebenkostenvorauszahlung",
                            1,
                            "pauschal",
                            rent.Price(15, 60),
                            0m,
                            0m
                        )
                    );
                }

                serviceStart = new DateOnly(date.Year, date.Month, 1);
            }

            var treatment =
                foreign ? PrintedVatTreatment.ReverseCharge
                : rentExempt ? PrintedVatTreatment.ExemptRent
                : supplier.SmallBusiness ? PrintedVatTreatment.SmallBusinessNoVat
                : PrintedVatTreatment.Standard;
            var purpose = Pools
                .SupplierCategories.First(c => c.Category == supplier.Category)
                .Purpose;
            var privateShare =
                supplier.Category == "electronics" && !original && rng.Chance(0.5)
                    ? rng.Pick([0.2m, 0.3m, 0.5m])
                    : 0m;
            var t = MakeTxn(
                Direction.Expense,
                supplier,
                privateShare > 0 ? Purpose.Mixed : purpose,
                currency,
                PricingMode.Net,
                lines,
                date,
                serviceStart,
                date,
                treatment,
                rng,
                NextNumber(supplier, rng),
                docDiscount: !original && rng.Chance(0.08) ? 0.03m : 0m,
                due: rng.Chance(0.7) ? date.AddDays(rng.Pick([7, 14, 30])) : null,
                expected: ["invoice_incoming"],
                privateShare: privateShare,
                review: foreign ? ["foreign_currency", "reverse_charge"] : null
            );
            PayExpense(rng, t, supplier, allowCash: false, onTimeOnly: original);
            AddDoc(
                rng,
                DocumentClass.Invoice,
                "invoice_incoming",
                supplier,
                Musician,
                t,
                xml: !original && rng.Chance(_g._config.XmlShare) && !foreign,
                extraHard: vatDespite ? "vat_despite_exemption" : null
            );
            return t;
        }

        /// <summary>
        /// A supplier's credit note (Gutschrift, Rechnungskorrektur) for goods returned, a
        /// defect or a bonus, with its original invoice. The supplier refunds the amount to
        /// the musician's account; the credit reduces the expense (§ 11 EStG, research §9.4).
        /// </summary>
        private void SupplierCreditNote(Rng rng, List<Party> suppliers)
        {
            var goods = suppliers
                .Where(s =>
                    SupplierPool.CurrencyOf(s) == Currency.Eur
                    && s.Category is not ("rehearsal_room" or "studio")
                )
                .ToList();
            if (goods.Count == 0)
            {
                IncomingInvoice(rng, rng.Pick(suppliers));
                return;
            }

            var supplier = rng.Pick(goods);
            var original = IncomingInvoice(rng.Child("original"), supplier, original: true);
            var reason = rng.Weighted<string>([("return", 5), ("defect", 3), ("bonus", 1)]);
            var first = original.Lines[0];
            List<LineInput> lines;
            switch (reason)
            {
                case "return":
                {
                    var item = rng.Pick(original.Lines);
                    var qty = item.Quantity > 1 && rng.Chance(0.5) ? 1m : item.Quantity;
                    lines =
                    [
                        new LineInput(
                            rng.Pick(["Rücksendung: ", "Retoure: ", "Rückgabe "])
                                + item.Description,
                            qty,
                            item.Unit,
                            -item.UnitPrice,
                            item.VatRate,
                            item.DiscountRate
                        ),
                    ];
                    break;
                }

                case "defect":
                {
                    var share = rng.Pick([0.1m, 0.15m, 0.2m, 0.25m, 0.3m]);
                    lines =
                    [
                        new LineInput(
                            $"Preisnachlass wegen Mangel ({(int)(share * 100)} %): {first.Description}",
                            1,
                            "pauschal",
                            -Math.Round(first.UnitPrice * first.Quantity * share, 2),
                            first.VatRate,
                            0m
                        ),
                    ];
                    break;
                }

                default:
                {
                    var share = rng.Pick([0.02m, 0.03m, 0.05m]);
                    lines =
                    [
                        new LineInput(
                            $"Bonus / Rückvergütung {_year}",
                            1,
                            "pauschal",
                            -Math.Max(1m, Math.Round(original.NetTotal.Minor / 100m * share, 2)),
                            first.VatRate,
                            0m
                        ),
                    ];
                    break;
                }
            }

            var date = Clamp(original.DocumentDate.AddDays(rng.Between(5, 40)));
            var credit = MakeTxn(
                Direction.Expense,
                supplier,
                original.Purpose,
                Currency.Eur,
                PricingMode.Net,
                lines,
                date,
                original.ServiceStart,
                original.ServiceEnd,
                original.PrintedVatTreatment,
                rng,
                rng.Pick(["GS-", "G-", "RK-"]) + NextNumber(supplier, rng),
                expected: [Subtypes.CreditNoteIncoming],
                corrects: original.Id
            );
            AddPayment(
                PaymentKind.Refund,
                Clamp(date.AddDays(rng.Between(1, 10))),
                credit.GrossTotal.Negate(),
                [new(credit.Id, credit.GrossTotal)],
                supplier,
                $"Gutschrift {credit.Number} {supplier.Name}"
            );
            AddDoc(
                rng,
                DocumentClass.Invoice,
                Subtypes.CreditNoteIncoming,
                supplier,
                Musician,
                credit,
                corrected: original
            );
        }

        /// <summary>A gig fee: log-normal, median 250 EUR (research §9.2), or a band leader's fee.</summary>
        private static decimal GigFee(Rng rng)
        {
            if (rng.Chance(0.15))
            {
                return (decimal)(Math.Round(rng.LogUniform(800, 5000) / 50) * 50);
            }

            var v = Math.Clamp(Math.Exp(rng.Normal(Math.Log(250), 0.76)), 80, 3000);
            var step = v < 300 ? 10 : 50;
            return (decimal)(Math.Round(v / step) * step);
        }

        private Party ForeignClient(Rng rng)
        {
            if (_foreignClient is not null)
            {
                return _foreignClient;
            }

            var path = $"{_path}/party/{_partyCounter++}";
            var prng = Rng.For(_g.Seed, path);
            var country = prng.Pick(["AT", "AT", "CH", "GB", "US"]);
            var name = Identities.CompanyName(prng, "organizer", country != "AT");
            _foreignClient = new Party
            {
                Id = _g.Id("pty", path),
                WorldId = WorldId,
                Kind = PartyKind.Organizer,
                Name = name,
                Category = "organizer",
                Address = Identities.ForeignAddress(prng, country),
                Email = Identities.Email(prng, name, person: false),
                VatId = country == "AT" ? "ATU" + prng.Digits(8) : null,
                Style = Identities.Style(
                    prng,
                    country is "GB" or "US" ? "en" : "de",
                    [DocumentClass.Contract],
                    HeldOutForWorld()
                ),
            };
            Add(_foreignClient);
            _ = rng;
            return _foreignClient;
        }

        private List<LineInput> PerformanceLines(Rng rng, decimal rate)
        {
            var lines = new List<LineInput>
            {
                new(
                    $"Konzert {rng.Pick(Pools.Venues)} – {Profile}",
                    1,
                    "pauschal",
                    GigFee(rng),
                    rate,
                    0m
                ),
            };
            if (rng.Chance(0.25))
            {
                lines.Add(
                    new LineInput(
                        "Probe",
                        rng.Between(1, 3),
                        "Termin",
                        rng.Price(60, 250),
                        rate,
                        0m
                    )
                );
            }

            if (rng.Chance(0.2))
            {
                // Re-invoiced travel costs follow the VAT rate of the main service.
                lines.Add(
                    new LineInput(
                        "Fahrtkosten",
                        rng.Between(40, 400),
                        "km",
                        rng.Pick([0.30m, 0.35m]),
                        rate,
                        0m
                    )
                );
            }

            return lines;
        }

        /// <summary>
        /// An outgoing invoice. VAT categories follow docs/research/german-musician-paperwork.md
        /// §9.2: small businesses print the § 19 note; others charge 7 % for performances and
        /// rights, 19 % for non-artistic services, are exempt for teaching (§ 4 Nr. 21) or
        /// with a certificate (§ 4 Nr. 20), or invoice clients abroad under reverse charge.
        /// </summary>
        private void OutgoingInvoice(
            Rng rng,
            List<Party> organizers,
            List<Party> students,
            List<Party> schools,
            bool forceXml
        )
        {
            var canTeach = students.Count + schools.Count > 0;
            var category = Musician.SmallBusiness
                ? rng.Weighted<string>([
                    ("performance", 50),
                    ("teaching", canTeach ? 40 : 0),
                    ("rights", 10),
                ])
                : rng.Weighted<string>([
                    ("performance", 40),
                    ("teaching", canTeach ? 29 : 0),
                    ("service", 20),
                    ("rights", 14),
                    ("cultural", _certificate20 ? 9 : 0),
                    ("reverse", 6),
                    ("mixed", 8),
                ]);
            var teaching = category == "teaching";
            var customer =
                category == "reverse" ? ForeignClient(rng)
                : teaching ? rng.Pick([.. students, .. schools])
                : rng.Pick(organizers);
            var currency = SupplierPool.CurrencyOf(customer);
            var date = RandomDate(rng, 10, 360);
            var small = Musician.SmallBusiness;
            var vatDespite = small && rng.Chance(_g._config.VatDespiteExemptionShare);
            decimal R(decimal rate) => small && !vatDespite ? 0m : rate;
            PrintedVatTreatment treatment;
            List<LineInput> lines;
            switch (category)
            {
                case "teaching":
                {
                    var exempt = !small && rng.Chance(0.7);
                    treatment =
                        small ? PrintedVatTreatment.SmallBusinessNoVat
                        : exempt ? PrintedVatTreatment.ExemptTeaching
                        : PrintedVatTreatment.Standard;
                    var rate = exempt ? 0m : R(0.19m);
                    var minutes = rng.Pick([30, 45, 45, 60]);
                    lines =
                    [
                        new LineInput(
                            $"Unterricht {rng.Pick(Pools.Instruments)} ({minutes} Min.)",
                            rng.Between(2, 8),
                            "Std.",
                            rng.Pick([25m, 30m, 35m, 38.5m, 42m, 45m, 52m, 56m, 60m, 67m])
                                * (
                                    minutes == 30 ? 0.7m
                                    : minutes == 60 ? 1.3m
                                    : 1m
                                ),
                            rate,
                            0m
                        ),
                    ];
                    if (rng.Chance(0.15))
                    {
                        lines.Add(
                            new LineInput(
                                "Unterrichtsmaterial",
                                1,
                                "pauschal",
                                rng.Price(8, 40),
                                rate,
                                0m
                            )
                        );
                    }

                    break;
                }

                case "service":
                    treatment = PrintedVatTreatment.Standard;
                    lines =
                    [
                        new LineInput(
                            rng.Pick([
                                $"DJ-Set {rng.Pick(Pools.Venues)}",
                                "Beschallung mit PA-Anlage",
                                "Tontechnik Veranstaltung",
                                "Moderation und Musikprogramm",
                            ]),
                            1,
                            "pauschal",
                            (decimal)(Math.Round(rng.LogUniform(150, 1200) / 10) * 10),
                            0.19m,
                            0m
                        ),
                    ];
                    break;
                case "rights":
                    treatment = small
                        ? PrintedVatTreatment.SmallBusinessNoVat
                        : PrintedVatTreatment.Standard;
                    lines =
                    [
                        new LineInput(
                            "Studioaufnahme inkl. Einräumung der Nutzungsrechte",
                            rng.Between(1, 3),
                            "Tag",
                            rng.Pick([200m, 250m, 300m, 350m, 400m, 500m, 600m]),
                            R(0.07m),
                            0m
                        ),
                    ];
                    break;
                case "cultural":
                    treatment = PrintedVatTreatment.ExemptCultural;
                    lines = PerformanceLines(rng, 0m);
                    break;
                case "reverse":
                    treatment = PrintedVatTreatment.ReverseCharge;
                    lines = PerformanceLines(rng, 0m);
                    break;
                case "mixed":
                    treatment = PrintedVatTreatment.Standard;
                    lines = PerformanceLines(rng, 0.07m);
                    lines.Add(
                        new LineInput("PA-Verleih", 1, "pauschal", rng.Price(80, 400), 0.19m, 0m)
                    );
                    break;
                default:
                    treatment = small
                        ? PrintedVatTreatment.SmallBusinessNoVat
                        : PrintedVatTreatment.Standard;
                    lines = PerformanceLines(rng, R(0.07m));
                    break;
            }

            var serviceEnd = date.AddDays(-rng.Between(0, 10));
            var serviceStart = teaching ? serviceEnd.AddDays(-rng.Between(20, 40)) : serviceEnd;
            var yearStart = new DateOnly(_year, 1, 1);
            var t = MakeTxn(
                Direction.Income,
                customer,
                teaching ? Purpose.TeachingIncome : Purpose.PerformanceFee,
                currency,
                PricingMode.Net,
                lines,
                date,
                serviceStart < yearStart ? yearStart : serviceStart,
                serviceEnd < yearStart ? yearStart : serviceEnd,
                treatment,
                rng,
                NextNumber(Musician, rng),
                due: date.AddDays(rng.Pick([14, 14, 30])),
                expected: ["invoice_outgoing"],
                review: currency != Currency.Eur ? ["foreign_currency", "reverse_charge"]
                    : category == "reverse" ? ["reverse_charge"]
                    : vatDespite ? ["vat_despite_exemption"]
                    : null
            );
            PayIncome(rng, t, customer);
            AddDoc(
                rng,
                DocumentClass.Invoice,
                "invoice_outgoing",
                Musician,
                customer,
                t,
                xml: (forceXml || rng.Chance(_g._config.XmlShare)) && !vatDespite,
                extraHard: vatDespite ? "vat_despite_exemption" : null
            );
        }

        /// <summary>
        /// A gig with a booking deposit: a deposit invoice (30 or 50 %) and a final invoice
        /// that deducts it (research §5). Each is paid on its own.
        /// </summary>
        private void DepositGig(Rng rng, List<Party> organizers)
        {
            var customer = rng.Pick(organizers);
            var small = Musician.SmallBusiness;
            var rate = small ? 0m : 0.07m;
            var treatment = small
                ? PrintedVatTreatment.SmallBusinessNoVat
                : PrintedVatTreatment.Standard;
            var fee = Math.Max(GigFee(rng), 400m);
            var share = rng.Pick([0.3m, 0.5m]);
            var deposit = Math.Round(fee * share, 2, MidpointRounding.AwayFromZero);
            var depositDate = RandomDate(rng, 10, 250);
            var gigDate = Clamp(depositDate.AddDays(rng.Between(20, 90)));
            var venue = rng.Pick(Pools.Venues);
            var number = NextNumber(Musician, rng);
            var first = MakeTxn(
                Direction.Income,
                customer,
                Purpose.PerformanceFee,
                Currency.Eur,
                PricingMode.Net,
                [
                    new LineInput(
                        $"Anzahlung {(int)(share * 100)} % – Konzert {venue} am {gigDate:dd.MM.yyyy}",
                        1,
                        "pauschal",
                        deposit,
                        rate,
                        0m
                    ),
                ],
                depositDate,
                gigDate,
                gigDate,
                treatment,
                rng,
                number,
                due: depositDate.AddDays(14),
                expected: ["invoice_outgoing"],
                note: "deposit invoice"
            );
            PayIncome(rng, first, customer, onTimeOnly: true);
            AddDoc(rng, DocumentClass.Invoice, "invoice_outgoing", Musician, customer, first);
            var finalDate = Clamp(gigDate.AddDays(rng.Between(0, 7)));
            var second = MakeTxn(
                Direction.Income,
                customer,
                Purpose.PerformanceFee,
                Currency.Eur,
                PricingMode.Net,
                [
                    new LineInput($"Konzert {venue} – {Profile}", 1, "pauschal", fee, rate, 0m),
                    new LineInput(
                        $"abzgl. Anzahlung lt. Rechnung {number} vom {depositDate:dd.MM.yyyy}",
                        1,
                        "pauschal",
                        -deposit,
                        rate,
                        0m
                    ),
                ],
                finalDate,
                gigDate,
                gigDate,
                treatment,
                rng,
                NextNumber(Musician, rng),
                due: finalDate.AddDays(14),
                expected: ["invoice_outgoing"],
                note: "final invoice after a deposit"
            );
            PayIncome(rng, second, customer);
            AddDoc(rng, DocumentClass.Invoice, "invoice_outgoing", Musician, customer, second);
        }

        private void CreditNote(Rng rng, Party issuer)
        {
            // A self-billed credit note (Gutschrift): the issuer pays the musician.
            var date = RandomDate(rng, 20, 360);
            var currency =
                issuer.Kind == PartyKind.StreamingPlatform
                    ? SupplierPool.CurrencyOf(issuer)
                    : Currency.Eur;
            var lines =
                issuer.Kind == PartyKind.BookingAgency
                    ? new List<LineInput>
                    {
                        new(
                            $"Gage {rng.Pick(Pools.Venues)}",
                            1,
                            "pauschal",
                            rng.Price(300, 3000),
                            Musician.SmallBusiness ? 0m : 0.07m,
                            0m
                        ),
                    }
                    :
                    [
                        new LineInput(
                            $"Streaming-Erlöse {rng.Pick(["Q1", "Q2", "Q3", "Q4"])}",
                            1,
                            "pauschal",
                            rng.Price(5, 400),
                            0m,
                            0m
                        ),
                    ];
            var t = MakeTxn(
                Direction.Income,
                issuer,
                issuer.Kind == PartyKind.BookingAgency ? Purpose.PerformanceFee : Purpose.Royalties,
                currency,
                PricingMode.Net,
                lines,
                date,
                date.AddDays(-rng.Between(10, 60)),
                date.AddDays(-rng.Between(0, 9)),
                currency != Currency.Eur ? PrintedVatTreatment.ReverseCharge
                    : Musician.SmallBusiness ? PrintedVatTreatment.SmallBusinessNoVat
                    : PrintedVatTreatment.Standard,
                rng,
                "GS-" + NextNumber(issuer, rng),
                expected: ["credit_note"],
                review: currency != Currency.Eur ? ["foreign_currency"] : null
            );
            PayIncome(rng, t, issuer);
            AddDoc(rng, DocumentClass.Invoice, "credit_note", issuer, Musician, t);
        }

        private void Cancellation(Rng rng, List<Party> organizers)
        {
            var customer = rng.Pick(organizers);
            var date = RandomDate(rng, 10, 330);
            var rate = Musician.SmallBusiness ? 0m : 0.07m;
            var fee = rng.Price(200, 1800);
            var original = MakeTxn(
                Direction.Income,
                customer,
                Purpose.PerformanceFee,
                Currency.Eur,
                PricingMode.Net,
                [
                    new LineInput(
                        $"Konzert {rng.Pick(Pools.Venues)} – {Profile}",
                        1,
                        "pauschal",
                        fee,
                        rate,
                        0m
                    ),
                ],
                date,
                date,
                date,
                Musician.SmallBusiness
                    ? PrintedVatTreatment.SmallBusinessNoVat
                    : PrintedVatTreatment.Standard,
                rng,
                NextNumber(Musician, rng),
                due: date.AddDays(14),
                expected: ["invoice_outgoing"],
                note: "cancelled by a Storno"
            );
            var stornoDate = Clamp(date.AddDays(rng.Between(2, 25)));
            var storno = MakeTxn(
                Direction.Income,
                customer,
                Purpose.PerformanceFee,
                Currency.Eur,
                PricingMode.Net,
                [
                    new LineInput(
                        $"Storno: Konzert – Rechnung {original.Number}",
                        1,
                        "pauschal",
                        -fee,
                        rate,
                        0m
                    ),
                ],
                stornoDate,
                date,
                date,
                original.PrintedVatTreatment,
                rng,
                NextNumber(Musician, rng),
                expected: ["cancellation"],
                corrects: original.Id
            );
            _payments.Add(
                new PaymentEvent
                {
                    Id = NextPaymentId(),
                    WorldId = WorldId,
                    Kind = PaymentKind.Cancellation,
                    Date = null,
                    Amount = Money.Zero(Currency.Eur),
                    Allocations =
                    [
                        new PaymentAllocation(original.Id, Money.Zero(Currency.Eur)),
                        new PaymentAllocation(storno.Id, Money.Zero(Currency.Eur)),
                    ],
                    CounterpartyId = customer.Id,
                }
            );
            // The original invoice is often filed as well.
            if (rng.Chance(0.5))
            {
                AddDoc(
                    rng,
                    DocumentClass.Invoice,
                    "invoice_outgoing",
                    Musician,
                    customer,
                    original,
                    countsAsExtra: true
                );
            }

            AddDoc(
                rng,
                DocumentClass.Invoice,
                "cancellation",
                Musician,
                customer,
                storno,
                corrected: original
            );
        }

        private void PlanReceipts(int count, List<Party> suppliers)
        {
            var receiptSuppliers = suppliers
                .Where(s =>
                    Pools.SupplierCategories.Any(c => c.Category == s.Category && c.IssuesReceipts)
                )
                .ToList();
            var attempt = 0;
            for (var i = 0; i < count; i++)
            {
                // A retry must draw from a new stream, or it would repeat the same receipt.
                var rng = _rng.Child(
                    attempt == 0 ? $"receipt/{i}" : $"receipt/{i}/retry/{attempt}"
                );
                var supplier = rng.Pick(receiptSuppliers);
                var category = supplier.Category!;
                var subtype = category switch
                {
                    "hotel" => "hotel_folio",
                    "travel" => "travel_ticket",
                    "taxi" => "taxi_receipt",
                    _ => "till_receipt",
                };
                var n = category switch
                {
                    "hotel" => rng.Between(1, 4),
                    "taxi" => 1,
                    "travel" => rng.Between(1, 2),
                    _ => rng.Weighted<int>([(1, 3), (2, 3), (3, 2), (4, 1), (6, 0.5)]),
                };
                var lines = CatalogueLines(
                    rng,
                    category,
                    n,
                    zeroVat: supplier.SmallBusiness,
                    discountChance: 0.05m
                );
                // A return needs another line, or the receipt would total zero.
                if (category != "hotel" && category != "taxi" && rng.Chance(0.1) && lines.Count > 1)
                {
                    // A return line with a negative quantity.
                    var r = lines[0];
                    lines.Add(r with { Description = "Rückgabe " + r.Description, Quantity = -1 });
                }

                var date = RandomDate(rng, 3, 360);
                var serviceStart =
                    category == "hotel" ? date.AddDays(-(int)lines[0].Quantity) : date;
                var privateShare = category == "electronics" && rng.Chance(0.4) ? 0.3m : 0m;
                var t = MakeTxn(
                    Direction.Expense,
                    supplier,
                    privateShare > 0
                        ? Purpose.Mixed
                        : Pools.SupplierCategories.First(c => c.Category == category).Purpose,
                    Currency.Eur,
                    PricingMode.Gross,
                    lines,
                    date,
                    serviceStart,
                    date,
                    supplier.SmallBusiness
                        ? PrintedVatTreatment.SmallBusinessNoVat
                        : PrintedVatTreatment.Standard,
                    rng,
                    rng.Chance(0.6) ? NextNumber(supplier, rng) : null,
                    expected: [subtype],
                    privateShare: privateShare
                );
                if (t.GrossTotal.IsNegative || t.GrossTotal.IsZero)
                {
                    _txns.Remove(t);
                    attempt++;
                    if (attempt > 20)
                    {
                        throw new InvalidOperationException(
                            $"No receipt with a positive total after {attempt} attempts in {WorldId}."
                        );
                    }

                    i--;
                    continue;
                }

                attempt = 0;
                PayExpense(rng, t, supplier, allowCash: true);
                AddDoc(rng, DocumentClass.Receipt, subtype, supplier, Musician, t);
            }
        }

        private void PlanContracts(int count, List<Party> organizers, List<Party> schools)
        {
            for (var i = 0; i < count; i++)
            {
                var rng = _rng.Child($"contract/{i}");
                var teaching = schools.Count > 0 && rng.Chance(0.35);
                var party = teaching ? rng.Pick(schools) : rng.Pick(organizers);
                var date = RandomDate(rng, 0, 300);
                var serviceStart = Clamp(date.AddDays(rng.Between(14, 60)));
                var serviceEnd = teaching
                    ? Clamp(serviceStart.AddDays(rng.Between(60, 180)))
                    : serviceStart;
                var lines = teaching
                    ? new List<LineInput>
                    {
                        new(
                            "Unterrichtsvergütung",
                            rng.Between(8, 40),
                            "Std.",
                            rng.Pick([28m, 32m, 35m, 40m]),
                            0m,
                            0m
                        ),
                    }
                    : [new LineInput("Gage", 1, "pauschal", rng.Price(250, 3500), 0m, 0m)];
                var t = MakeTxn(
                    Direction.Income,
                    party,
                    teaching ? Purpose.TeachingIncome : Purpose.PerformanceFee,
                    Currency.Eur,
                    PricingMode.Net,
                    lines,
                    date,
                    serviceStart,
                    serviceEnd,
                    teaching ? PrintedVatTreatment.ExemptTeaching : PrintedVatTreatment.NotStated,
                    rng,
                    rng.Chance(0.5) ? $"V-{_year}-{rng.Between(10, 999):000}" : null,
                    expected: ["contract"]
                );
                if (serviceEnd <= YearEnd)
                {
                    PayIncome(rng, t, party, fromDate: serviceEnd);
                }

                AddDoc(
                    rng,
                    DocumentClass.Contract,
                    teaching ? "teaching_agreement" : "performance_contract",
                    party,
                    Musician,
                    t,
                    subject: teaching
                        ? party.Name
                        : $"{rng.Pick(Pools.Venues)} {party.Address.City}"
                );
            }
        }

        private void PlanRoyalties(int count, Party society, Party? platform)
        {
            for (var i = 0; i < count; i++)
            {
                var rng = _rng.Child($"royalty/{i}");
                var issuer = platform is not null && rng.Chance(0.3) ? platform : society;
                var currency = issuer == platform ? SupplierPool.CurrencyOf(issuer) : Currency.Eur;
                // Most statements list a handful of works; about a quarter list every work
                // per kind of use, which runs over several pages (with carry-over rows).
                var titles = rng.Chance(0.25)
                    ?
                    [
                        .. Pools.WorkTitles.SelectMany(w =>
                            new[] { "", " (Live)", " (Radio Edit)" }.Select(v => w + v)
                        ),
                    ]
                    : Pools.WorkTitles;
                var works = rng.Sample(
                    titles,
                    titles.Count > Pools.WorkTitles.Count ? rng.Between(30, 55) : rng.Between(3, 14)
                );
                var lines = works
                    .Select(w => new LineInput(
                        w,
                        rng.Between(1, 60),
                        rng.Pick(["Aufführungen", "Sendungen", "Streams (Tsd.)"]),
                        rng.Price(0.2, 9),
                        0m,
                        0m
                    ))
                    .ToList();
                var date = RandomDate(rng, 30, 350);
                var t = MakeTxn(
                    Direction.Income,
                    issuer,
                    Purpose.Royalties,
                    currency,
                    PricingMode.Net,
                    lines,
                    date,
                    new DateOnly(_year - 1, 1, 1),
                    new DateOnly(_year - 1, 12, 31),
                    PrintedVatTreatment.NotStated,
                    rng,
                    $"AB-{_year}-{rng.Digits(6)}",
                    expected: ["royalty_statement"],
                    review: currency != Currency.Eur ? ["foreign_currency"] : null
                );
                PayIncome(rng, t, issuer, onTimeOnly: true);
                AddDoc(
                    rng,
                    DocumentClass.RoyaltyStatement,
                    "distribution_statement",
                    issuer,
                    Musician,
                    t
                );
            }
        }

        private void PlanInsurance(int count, Party insurer)
        {
            for (var i = 0; i < count; i++)
            {
                var rng = _rng.Child($"insurance/{i}");
                var date = RandomDate(rng, 0, 340);
                var premium = rng.Price(60, 900);
                // Insurance tax (19 %) is not VAT; it is shown as a separate line.
                var lines = new List<LineInput>
                {
                    new(
                        $"Instrumentenversicherung {rng.Pick(Pools.Instruments)}",
                        1,
                        "Jahr",
                        premium,
                        0m,
                        0m
                    ),
                    new(
                        "Versicherungsteuer 19 %",
                        1,
                        "pauschal",
                        Math.Round(premium * 0.19m, 2, MidpointRounding.AwayFromZero),
                        0m,
                        0m
                    ),
                };
                var t = MakeTxn(
                    Direction.Expense,
                    insurer,
                    Purpose.Insurance,
                    Currency.Eur,
                    PricingMode.Net,
                    lines,
                    date,
                    date,
                    Clamp(date.AddDays(364)),
                    PrintedVatTreatment.InsuranceTax,
                    rng,
                    $"VS-{rng.Digits(4)}-{rng.Digits(6)}",
                    due: date.AddDays(14),
                    expected: ["premium_notice"],
                    review: ["insurance_tax_not_vat"]
                );
                PayExpense(rng, t, insurer, allowCash: false, onTimeOnly: true);
                AddDoc(
                    rng,
                    DocumentClass.Insurance,
                    rng.Chance(0.5) ? "premium_notice" : "policy_schedule",
                    insurer,
                    Musician,
                    t
                );
            }
        }

        private void PlanAdministrative(int count, Party ksk, Party taxOffice)
        {
            for (var i = 0; i < count; i++)
            {
                var rng = _rng.Child($"admin/{i}");
                var kskNotice = i % 2 == 0;
                var issuer = kskNotice ? ksk : taxOffice;
                var date = RandomDate(rng, 0, 300);
                var amount = kskNotice ? rng.Price(40, 420) : rng.Price(150, 2400);
                var months = kskNotice ? 12 - date.Month + 1 : 0;
                var quarters = kskNotice ? 0 : (12 - date.Month) / 3 + 1;
                var lines = kskNotice
                    ? new List<LineInput>
                    {
                        new("Monatlicher Beitrag", months, "Monate", amount, 0m, 0m),
                    }
                    :
                    [
                        new LineInput(
                            "Vorauszahlung Einkommensteuer",
                            quarters,
                            "Quartale",
                            amount,
                            0m,
                            0m
                        ),
                    ];
                var t = MakeTxn(
                    kskNotice ? Direction.Expense : Direction.Neutral,
                    issuer,
                    kskNotice ? Purpose.SocialInsurance : Purpose.TaxOffice,
                    Currency.Eur,
                    PricingMode.Net,
                    lines,
                    date,
                    new DateOnly(_year, date.Month, 1),
                    YearEnd,
                    PrintedVatTreatment.NotStated,
                    rng,
                    kskNotice
                        ? $"{rng.Digits(2)} {rng.Digits(6)} {rng.Letters(1)} {rng.Digits(3)}"
                        : Identities.TaxNumber(rng),
                    expected: [kskNotice ? "contribution_notice" : "prepayment_notice"],
                    review: kskNotice ? ["social_insurance"] : ["private_tax_payment"]
                );
                // One payment per month or quarter.
                var periods = kskNotice ? months : quarters;
                for (var k = 0; k < periods; k++)
                {
                    var payDate = kskNotice
                        ? new DateOnly(_year, date.Month, 15).AddMonths(k)
                        : new DateOnly(_year, 3 * (((date.Month - 1) / 3) + k) + 3, 10);
                    if (payDate > YearEnd)
                    {
                        break;
                    }

                    var each = Money.Exact(amount, Currency.Eur).Negate();
                    _payments.Add(
                        new PaymentEvent
                        {
                            Id = NextPaymentId(),
                            WorldId = WorldId,
                            Kind = PaymentKind.OnTime,
                            Date = payDate,
                            Amount = each,
                            Allocations = [new PaymentAllocation(t.Id, each.Negate())],
                            AccountIban = BusinessAccount.Iban,
                            CounterpartyId = issuer.Id,
                            Reference = (kskNotice ? "Beitrag " : "ESt-VZ ") + t.Number,
                            Private = !kskNotice,
                        }
                    );
                }

                AddDoc(
                    rng,
                    DocumentClass.Administrative,
                    kskNotice ? "contribution_notice" : "prepayment_notice",
                    issuer,
                    Musician,
                    t
                );
            }
        }

        /// <summary>Business expenses whose expected receipt is missing (an explicit, labelled fact).</summary>
        private void PlanUndocumented(List<Party> suppliers)
        {
            var rng = _rng.Child("undocumented");
            var n = rng.Between(1, 4);
            for (var i = 0; i < n; i++)
            {
                var supplier = rng.Pick(
                    suppliers.Where(s => SupplierPool.CurrencyOf(s) == Currency.Eur).ToList()
                );
                var lines = CatalogueLines(
                    rng,
                    supplier.Category!,
                    1,
                    zeroVat: supplier.SmallBusiness
                );
                var date = RandomDate(rng, 5, 350);
                var t = MakeTxn(
                    Direction.Expense,
                    supplier,
                    Pools.SupplierCategories.First(c => c.Category == supplier.Category).Purpose,
                    Currency.Eur,
                    PricingMode.Gross,
                    lines,
                    date,
                    date,
                    date,
                    PrintedVatTreatment.Standard,
                    rng,
                    expected: ["till_receipt"],
                    review: ["missing_document"],
                    note: "receipt missing"
                );
                PayExpense(rng, t, supplier, allowCash: false, onTimeOnly: true);
            }
        }

        private void PlanPrivate()
        {
            var rng = _rng.Child("private");
            var payee = CreatePersons(PartyKind.PrivatePayee, 1)[0];
            // With coverage forced, enough private card payments make the yearly statement
            // span several pages, so that a mixed (native + raster) variant exists.
            var n = _g._config.EnsureCoverage ? rng.Between(45, 55) : rng.Between(15, 60);
            for (var i = 0; i < n; i++)
            {
                var date = RandomDate(rng, 0, 364);
                var amount = Money.Exact(rng.Price(8, 180), Currency.Eur);
                var purpose = rng.Pick(Pools.PrivatePurposes);
                var t = MakeTxn(
                    Direction.Neutral,
                    payee,
                    Purpose.Private,
                    Currency.Eur,
                    PricingMode.Gross,
                    [new LineInput(purpose, 1, "pauschal", amount.ToDecimal(), 0m, 0m)],
                    date,
                    date,
                    date,
                    PrintedVatTreatment.NotStated,
                    rng,
                    note: "private payment on the business account"
                );
                _payments.Add(
                    new PaymentEvent
                    {
                        Id = NextPaymentId(),
                        WorldId = WorldId,
                        Kind = PaymentKind.OnTime,
                        Date = date,
                        Amount = amount.Negate(),
                        Allocations = [new PaymentAllocation(t.Id, amount)],
                        AccountIban = BusinessAccount.Iban,
                        CounterpartyId = payee.Id,
                        Reference = purpose,
                        Private = true,
                    }
                );
            }
        }

        private void PlanUnknown(int count, IReadOnlyList<string> families)
        {
            for (var i = 0; i < count; i++)
            {
                var rng = _rng.Child($"unknown/{i}");
                var family =
                    _g._config.EnsureCoverage && i < families.Count
                        ? families[i]
                        : rng.Pick(families);
                var kind = family["unknown_".Length..];
                var issuer = CreatePersons(PartyKind.PrivatePayee, 1)[0];
                var path = $"{_path}/doc/{_docCounter++}";
                _docs.Add(
                    new DocumentSpec
                    {
                        Id = _g.Id("doc", path),
                        WorldId = WorldId,
                        Split = Split,
                        Class = DocumentClass.Unknown,
                        Subtype = kind,
                        Family = family,
                        Issuer = issuer,
                        Recipient = Musician,
                        Style = Identities.Style(
                            rng,
                            "de",
                            [DocumentClass.Unknown],
                            new HashSet<string>()
                        ),
                        Currency = Currency.Eur,
                        TransactionIds = [],
                        DocumentDate = RandomDate(rng),
                        MusicianProfile = Profile,
                        Subject = rng.Pick(Pools.Venues),
                        TaxYear = _year,
                    }
                );
            }
        }

        private void PlanStatements(int count, Party bank)
        {
            if (count <= 0)
            {
                return;
            }

            var rng = _rng.Child("statements");
            var months = Math.Max(1, 12 / count);
            var opening = Money.Exact(rng.Price(300, 9000), Currency.Eur);
            // A statement shows the EUR amount booked, also for foreign-currency payments.
            var bankPayments = _payments
                .Where(p =>
                    p.AccountIban == BusinessAccount.Iban
                    && p.Date is not null
                    && (p.Amount.Currency == Currency.Eur || p.BookedAmount is not null)
                )
                .Select(p => p.BookedAmount is { } b ? p with { Amount = b } : p)
                .OrderBy(p => p.Date)
                .ThenBy(p => p.Id, StringComparer.Ordinal)
                .ToList();
            for (var i = 0; i < count; i++)
            {
                var start = new DateOnly(_year, 1, 1).AddMonths(i * months);
                if (start.Year != _year)
                {
                    break;
                }

                var end = i == count - 1 ? YearEnd : start.AddMonths(months).AddDays(-1);
                if (end > YearEnd)
                {
                    end = YearEnd;
                }

                var inPeriod = bankPayments.Where(p => p.Date >= start && p.Date <= end).ToList();
                var docRng = rng.Child($"statement/{i}");
                var path = $"{_path}/doc/{_docCounter++}";
                var txnIds = inPeriod
                    .SelectMany(p => p.Allocations.Select(a => a.TransactionId))
                    .Distinct()
                    .Order(StringComparer.Ordinal)
                    .ToList();
                var family = FamilyFor(bank, DocumentClass.BankStatement, docRng);
                _docs.Add(
                    new DocumentSpec
                    {
                        Id = _g.Id("doc", path),
                        WorldId = WorldId,
                        Split = Split,
                        Class = DocumentClass.BankStatement,
                        Subtype = "account_statement",
                        Family = family,
                        Issuer = bank,
                        Recipient = Musician,
                        Style = bank.Style!,
                        Currency = Currency.Eur,
                        TransactionIds = txnIds,
                        DocumentNumber = $"{i + 1}/{_year}",
                        DocumentDate = Clamp(end.AddDays(1)),
                        StatementPayments = inPeriod,
                        OpeningBalance = opening,
                        PeriodStart = start,
                        PeriodEnd = end,
                        AccountIban = BusinessAccount.Iban,
                        Parties = _byId,
                        MusicianProfile = Profile,
                        TaxYear = _year,
                        HardCases = inPeriod.Count > 25 ? ["carry_over"] : [],
                    }
                );
                opening += Money.Sum(inPeriod.Select(p => p.Amount), Currency.Eur);
            }
        }

        // ---- Payments ---------------------------------------------------------------------

        private string NextPaymentId() => _g.Id("pay", $"{_path}/pay/{_payCounter++}");

        private void PayExpense(
            Rng rng,
            EconomicTransaction t,
            Party counterparty,
            bool allowCash,
            bool onTimeOnly = false
        )
        {
            var kind = onTimeOnly
                ? PaymentKind.OnTime
                : rng.Weighted<PaymentKind>(
                    allowCash
                        ?
                        [
                            (PaymentKind.Cash, 4),
                            (PaymentKind.OnTime, 5),
                            (PaymentKind.Refund, 0.4),
                        ]
                        :
                        [
                            (PaymentKind.OnTime, 6),
                            (PaymentKind.Delayed, 1.5),
                            (PaymentKind.Partial, 0.6),
                            (PaymentKind.Unpaid, 0.5),
                            (PaymentKind.Overpayment, 0.2),
                        ]
                );
            var gross = t.GrossTotal;
            var reference = t.Number is { } n ? $"{n} {counterparty.Name}" : counterparty.Name;
            switch (kind)
            {
                case PaymentKind.Cash:
                    AddPayment(
                        PaymentKind.Cash,
                        t.DocumentDate,
                        gross.Negate(),
                        [new(t.Id, gross)],
                        counterparty,
                        reference,
                        account: null
                    );
                    break;
                case PaymentKind.OnTime:
                    AddPayment(
                        PaymentKind.OnTime,
                        Clamp(t.DocumentDate.AddDays(rng.Between(0, 10))),
                        gross.Negate(),
                        [new(t.Id, gross)],
                        counterparty,
                        reference
                    );
                    break;
                case PaymentKind.Delayed:
                    AddPayment(
                        PaymentKind.Delayed,
                        Clamp(t.DocumentDate.AddDays(rng.Between(35, 80))),
                        gross.Negate(),
                        [new(t.Id, gross)],
                        counterparty,
                        reference
                    );
                    break;
                case PaymentKind.Partial:
                {
                    // Instalments: monthly rates for larger purchases, else two payments.
                    var parts =
                        gross.Minor >= 60000 && t.DocumentDate.Month <= 9 ? rng.Between(2, 3) : 2;
                    var each = gross.Minor / parts;
                    var paid = 0L;
                    for (var k = 0; k < parts; k++)
                    {
                        var part = new Money(
                            k == parts - 1 ? gross.Minor - paid : each,
                            gross.Currency
                        );
                        paid += part.Minor;
                        AddPayment(
                            PaymentKind.Partial,
                            Clamp(t.DocumentDate.AddDays(rng.Between(3, 12) + (30 * k))),
                            part.Negate(),
                            [new(t.Id, part)],
                            counterparty,
                            $"{reference} Rate {k + 1}"
                        );
                    }

                    break;
                }

                case PaymentKind.Overpayment:
                {
                    var extra = new Money(rng.Between(100, 2000), gross.Currency);
                    AddPayment(
                        PaymentKind.Overpayment,
                        Clamp(t.DocumentDate.AddDays(rng.Between(1, 10))),
                        (gross + extra).Negate(),
                        [new(t.Id, gross + extra)],
                        counterparty,
                        reference
                    );
                    AddPayment(
                        PaymentKind.Refund,
                        Clamp(t.DocumentDate.AddDays(rng.Between(20, 40))),
                        extra,
                        [new(t.Id, extra.Negate())],
                        counterparty,
                        "Erstattung Überzahlung " + reference
                    );
                    break;
                }

                case PaymentKind.Refund:
                {
                    AddPayment(
                        PaymentKind.OnTime,
                        t.DocumentDate,
                        gross.Negate(),
                        [new(t.Id, gross)],
                        counterparty,
                        reference
                    );
                    AddPayment(
                        PaymentKind.Refund,
                        Clamp(t.DocumentDate.AddDays(rng.Between(3, 20))),
                        gross,
                        [new(t.Id, gross.Negate())],
                        counterparty,
                        "Gutschrift Rückgabe " + reference
                    );
                    break;
                }

                default:
                    AddPayment(
                        PaymentKind.Unpaid,
                        null,
                        Money.Zero(gross.Currency),
                        [new(t.Id, Money.Zero(gross.Currency))],
                        counterparty,
                        reference,
                        account: null
                    );
                    break;
            }
        }

        private void PayIncome(
            Rng rng,
            EconomicTransaction t,
            Party counterparty,
            bool onTimeOnly = false,
            DateOnly? fromDate = null
        )
        {
            var kind = onTimeOnly
                ? PaymentKind.OnTime
                : rng.Weighted<PaymentKind>([
                    (PaymentKind.OnTime, 6),
                    (PaymentKind.Delayed, 2),
                    (PaymentKind.Partial, 0.5),
                    (PaymentKind.Unpaid, 0.6),
                    (PaymentKind.WrittenOff, 0.2),
                ]);
            var gross = t.GrossTotal;
            var start = fromDate ?? t.DocumentDate;
            var reference = t.Number is { } n
                ? $"{(t.Direction == Direction.Income && counterparty.Kind != PartyKind.StreamingPlatform ? "Rechnung " : "")}{n}"
                : counterparty.Name;
            switch (kind)
            {
                case PaymentKind.OnTime:
                    AddPayment(
                        PaymentKind.OnTime,
                        Clamp(start.AddDays(rng.Between(3, 14))),
                        gross,
                        [new(t.Id, gross)],
                        counterparty,
                        reference
                    );
                    break;
                case PaymentKind.Delayed:
                    AddPayment(
                        PaymentKind.Delayed,
                        Clamp(start.AddDays(rng.Between(35, 90))),
                        gross,
                        [new(t.Id, gross)],
                        counterparty,
                        reference
                    );
                    break;
                case PaymentKind.Partial:
                {
                    var first = new Money(gross.Minor * 6 / 10, gross.Currency);
                    var second = gross - first;
                    AddPayment(
                        PaymentKind.Partial,
                        Clamp(start.AddDays(rng.Between(5, 20))),
                        first,
                        [new(t.Id, first)],
                        counterparty,
                        reference + " Teilzahlung"
                    );
                    AddPayment(
                        PaymentKind.Partial,
                        Clamp(start.AddDays(rng.Between(40, 70))),
                        second,
                        [new(t.Id, second)],
                        counterparty,
                        reference + " Rest"
                    );
                    break;
                }

                case PaymentKind.WrittenOff:
                    AddPayment(
                        PaymentKind.WrittenOff,
                        null,
                        Money.Zero(gross.Currency),
                        [new(t.Id, Money.Zero(gross.Currency))],
                        counterparty,
                        reference,
                        account: null
                    );
                    break;
                default:
                    AddPayment(
                        PaymentKind.Unpaid,
                        null,
                        Money.Zero(gross.Currency),
                        [new(t.Id, Money.Zero(gross.Currency))],
                        counterparty,
                        reference,
                        account: null
                    );
                    break;
            }
        }

        private void AddPayment(
            PaymentKind kind,
            DateOnly? date,
            Money amount,
            List<PaymentAllocation> allocations,
            Party counterparty,
            string reference,
            string? account = ""
        )
        {
            // Foreign-currency payments are booked on the EUR account at the day's rate.
            var iban = account == "" ? BusinessAccount.Iban : account;
            Money? booked =
                amount.Currency != Currency.Eur && iban is not null && date is { } d
                    ? ExchangeRateTable.Convert(
                        amount,
                        _g._rates.Lookup(amount.Currency, d)!.Value.Rate
                    )
                    : null;
            _payments.Add(
                new PaymentEvent
                {
                    Id = NextPaymentId(),
                    WorldId = WorldId,
                    Kind = kind,
                    Date = date,
                    Amount = amount,
                    BookedAmount = booked,
                    Allocations = allocations,
                    AccountIban = iban,
                    CounterpartyId = counterparty.Id,
                    Reference = reference,
                }
            );
        }

        /// <summary>Merge some on-time payments of the same customer into one combined transfer.</summary>
        private void CombineTransfers()
        {
            var rng = _rng.Child("combine");
            var candidates = _payments
                .Where(p =>
                    p.Kind == PaymentKind.OnTime
                    && p.Amount.Minor > 0
                    && p.Allocations.Count == 1
                    && p.AccountIban is not null
                    && p.Amount.Currency == Currency.Eur
                )
                .GroupBy(p => p.CounterpartyId)
                .Where(g => g.Count() >= 2)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .ToList();
            foreach (var group in candidates)
            {
                if (!rng.Chance(0.5))
                {
                    continue;
                }

                var pair = group.OrderBy(p => p.Id, StringComparer.Ordinal).Take(2).ToList();
                foreach (var p in pair)
                {
                    _payments.Remove(p);
                }

                var date = pair.Max(p => p.Date)!.Value;
                _payments.Add(
                    new PaymentEvent
                    {
                        Id = NextPaymentId(),
                        WorldId = WorldId,
                        Kind = PaymentKind.Combined,
                        Date = date,
                        Amount = pair[0].Amount + pair[1].Amount,
                        Allocations = [.. pair.SelectMany(p => p.Allocations)],
                        AccountIban = pair[0].AccountIban,
                        CounterpartyId = group.Key,
                        Reference = string.Join(" + ", pair.Select(p => p.Reference)),
                    }
                );
            }
        }

        // ---- Documents --------------------------------------------------------------------

        private void AddDoc(
            Rng rng,
            DocumentClass c,
            string subtype,
            Party issuer,
            Party recipient,
            EconomicTransaction t,
            bool xml = false,
            bool countsAsExtra = false,
            EconomicTransaction? corrected = null,
            string? subject = null,
            string? extraHard = null
        )
        {
            _ = countsAsExtra;
            var path = $"{_path}/doc/{_docCounter++}";
            var docRng = Rng.For(_g.Seed, path + "/plan");
            var family = FamilyFor(issuer, c, docRng);
            var style = issuer.Style ?? Identities.Style(docRng, "de", [c], _g._heldOutFamilies);
            var forceEnglish =
                _g._config.EnsureCoverage
                && c == DocumentClass.Invoice
                && !_englishCovered
                && style.Locale.Language != "en";
            if (c == DocumentClass.Invoice && (style.Locale.Language == "en" || forceEnglish))
            {
                _englishCovered = true;
            }

            if ((family == "invoice_english" || forceEnglish) && style.Locale.Language != "en")
            {
                style = style with { Locale = Identities.Locale(docRng, "en") };
            }

            var absent = new HashSet<string>(StringComparer.Ordinal);
            if (c == DocumentClass.Receipt)
            {
                absent.Add("recipient_name");
                if (docRng.Chance(0.3))
                {
                    absent.Add("issuer_vat_id");
                }
            }

            if (t.Number is null)
            {
                absent.Add("document_number");
            }

            if (t.DueDate is null)
            {
                absent.Add("due_date");
            }

            if (docRng.Chance(0.3))
            {
                absent.Add("service_period");
            }

            if (docRng.Chance(0.2))
            {
                absent.Add("issuer_iban");
            }

            var hard = new List<string>();
            if (extraHard is not null)
            {
                hard.Add(extraHard);
            }

            Money? printedVat = null;
            var forcedMismatch =
                extraHard is null
                && _g._config.VatMismatchShare > 0
                && c is DocumentClass.Invoice or DocumentClass.Receipt
                && !t.VatTotal.IsZero
                && docRng.Chance(_g._config.VatMismatchShare);
            if (
                forcedMismatch
                || extraHard is null && docRng.Chance(_g._config.HardCaseShare)
                || (_g._config.EnsureCoverage && _docCounter <= 6)
            )
            {
                var options = new List<string> { "correction_overlay", "two_totals" };
                if (c is DocumentClass.Invoice or DocumentClass.Receipt && !t.VatTotal.IsZero)
                {
                    options.Add("vat_mismatch");
                }

                if (c is DocumentClass.Invoice or DocumentClass.Receipt)
                {
                    options.Add("ambiguous_date");
                }

                var pick =
                    forcedMismatch ? "vat_mismatch"
                    : _g._config.EnsureCoverage && _docCounter <= 6
                        ? options[(_docCounter - 1) % options.Count]
                    : docRng.Pick(options);
                hard.Add(pick);
                if (pick == "vat_mismatch")
                {
                    // Errors a reader can see: the other rate applied, swapped digits, or an
                    // amount off by whole cents, tens or euros. One or two cents are within
                    // rounding and would be undetectable, so they are not generated.
                    var vat = t.VatTotal.Minor;
                    var wrongRate =
                        t.VatGroups.Count == 1
                            ? (long)
                                Math.Round(
                                    t.VatGroups[0].Net.Minor
                                        * (t.VatGroups[0].Rate == 0.19m ? 0.07m : 0.19m),
                                    MidpointRounding.AwayFromZero
                                )
                            : vat + 100;
                    // Digits of the absolute value: a credit note's VAT is negative, and a
                    // minus sign is no digit to swap (two-digit credit-note VAT crashed).
                    var digits = Math.Abs(vat).ToString(CultureInfo.InvariantCulture);
                    var swapped =
                        digits.Length >= 3 && digits[^2] != digits[^3]
                            ? Math.Sign(vat)
                                * long.Parse(
                                    string.Concat(digits[..^3], digits[^2], digits[^3], digits[^1]),
                                    CultureInfo.InvariantCulture
                                )
                            : vat + 10;
                    var wrong = docRng.Weighted<long>([
                        (wrongRate, 3),
                        (swapped, 2),
                        (vat + docRng.Pick([10L, -10L, 50L]), 1),
                        (vat + docRng.Pick([100L, -100L, 1000L]), 2),
                    ]);
                    printedVat = new Money(wrong == vat ? vat + 100 : wrong, t.Currency);
                }

                if (pick == "ambiguous_date")
                {
                    style = style with
                    {
                        Locale = Identities.Locale(docRng, "en") with
                        {
                            DateStyle = docRng.Chance(0.5)
                                ? DateStyle.BritishNumeric
                                : DateStyle.UsNumeric,
                        },
                    };
                }
            }

            _docs.Add(
                new DocumentSpec
                {
                    Id = _g.Id("doc", path),
                    WorldId = WorldId,
                    Split = Split,
                    Class = c,
                    Subtype = subtype,
                    Family = family,
                    Issuer = issuer,
                    Recipient = recipient,
                    Style = style,
                    Currency = t.Currency,
                    TransactionIds = corrected is null ? [t.Id] : [t.Id, corrected.Id],
                    Transaction = t,
                    Corrected = corrected,
                    DocumentNumber = t.Number,
                    DocumentDate = t.DocumentDate,
                    AbsentFields = absent,
                    HardCases = hard,
                    PrintedVatTotal = printedVat,
                    VatTable =
                        c is DocumentClass.Invoice or DocumentClass.Receipt
                        && docRng.Chance(
                            t.VatGroups.Count > 1 ? 0.85
                            : c == DocumentClass.Receipt ? 0.5
                            : 0.25
                        ),
                    SupplierId = issuer.Kind == PartyKind.Supplier ? issuer.Id : null,
                    MusicianProfile = Profile,
                    Subject = subject,
                    Xml =
                        xml && c == DocumentClass.Invoice
                            ? (docRng.Chance(0.5) ? XmlMode.Hybrid : XmlMode.XmlOnly)
                            : XmlMode.None,
                    TaxYear = _year,
                }
            );
        }

        private List<VariantSpec> PlanVariants(List<DocumentSpec> docs, int count)
        {
            var rng = _rng.Child("variants");
            var variants = new List<VariantSpec>();
            var eligible = docs.Where(d => d.Xml != XmlMode.XmlOnly).ToList();
            if (eligible.Count == 0 || count <= 0)
            {
                return variants;
            }

            var cfg = _g._config;
            var total = cfg.DegradedShare + cfg.RasterShare + cfg.MixedShare;
            var training =
                Split
                is Splits.Train
                    or Splits.Validation
                    or Splits.ValidationUnseenTemplate
                    or Splits.Calibration;
            for (var i = 0; i < count; i++)
            {
                VariantKind kind;
                if (cfg.EnsureCoverage && i < 3)
                {
                    kind = (VariantKind)(i + 1);
                }
                else if (cfg.EnsureCoverage && i < 6)
                {
                    kind = VariantKind.Degraded;
                }
                else
                {
                    kind = rng.Weighted<VariantKind>([
                        (VariantKind.Degraded, cfg.DegradedShare / total),
                        (VariantKind.RasterClean, cfg.RasterShare / total),
                        (VariantKind.Mixed, cfg.MixedShare / total),
                    ]);
                }

                DocumentSpec parent;
                if (kind == VariantKind.Mixed)
                {
                    // Prefer documents with many rows (likely multi-page), else the one with
                    // the most rows. A single-page parent gives a raster-only document.
                    static int Rows(DocumentSpec d) =>
                        Math.Max(d.StatementPayments.Count, d.Transaction?.Lines.Count ?? 0);
                    var multi = eligible.Where(d => Rows(d) >= 30).ToList();
                    parent =
                        multi.Count > 0
                            ? rng.Pick(multi)
                            : eligible
                                .OrderByDescending(Rows)
                                .ThenBy(d => d.Id, StringComparer.Ordinal)
                                .First();
                }
                else
                {
                    parent = rng.Pick(eligible);
                }

                var severity = kind switch
                {
                    VariantKind.Degraded when cfg.EnsureCoverage && i < 3 => SeverityTier.Medium,
                    VariantKind.Degraded => rng.Weighted<SeverityTier>(
                        training && cfg.HoldOutSevereFromTraining
                            ? [(SeverityTier.Light, 4), (SeverityTier.Medium, 3)]
                            :
                            [
                                (SeverityTier.Light, 4),
                                (SeverityTier.Medium, 3),
                                (SeverityTier.Severe, 1.5),
                            ]
                    ),
                    VariantKind.Mixed => SeverityTier.Light,
                    _ => SeverityTier.None,
                };
                if (cfg.EnsureCoverage && kind == VariantKind.Degraded && i >= 3 && i < 6)
                {
                    severity = (SeverityTier)(i - 3 + 1);
                }

                variants.Add(
                    new VariantSpec(
                        _g.Id("doc", $"{_path}/variant/{i}"),
                        parent.Id,
                        kind,
                        severity,
                        Split
                    )
                );
            }

            return variants;
        }
    }
}

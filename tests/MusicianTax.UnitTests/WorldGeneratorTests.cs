using System.Text.Json;
using MusicianTax.Schema;
using MusicianTax.Synthesis;

namespace MusicianTax.UnitTests;

public class WorldGeneratorTests
{
    private static readonly SynthesisConfig Config = new()
    {
        Name = "test",
        Seed = 42,
        SplitDocumentTargets = new Dictionary<string, int> { [Splits.Train] = 40 },
        SupplierPoolSize = 40,
    };

    private static World Generate(int index, string split = Splits.Train) =>
        new WorldGenerator(Config, SupplierPool.Build(Config)).Generate(index, split);

    [Fact]
    public void Generation_is_deterministic()
    {
        var a = JsonSerializer.Serialize(Generate(3), Json.Compact);
        var b = JsonSerializer.Serialize(Generate(3), Json.Compact);
        Assert.Equal(a, b);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void Worlds_pass_the_ledger_validator(int index)
    {
        var world = Generate(index);
        Assert.Empty(LedgerValidator.Validate(world));
        Assert.Contains(world.Documents, d => d.Class == DocumentClass.BankStatement);
        Assert.Contains(world.Documents, d => d.Class == DocumentClass.Invoice);
        Assert.InRange(
            world.DocumentCount,
            Config.DocumentsPerWorldMin - 3,
            Config.DocumentsPerWorldMax + 6
        );
    }

    [Fact]
    public void Unseen_supplier_worlds_use_only_held_out_suppliers_and_vice_versa()
    {
        var pool = SupplierPool.Build(Config);
        var heldOut = pool.HeldOut.Select(s => s.Id).ToHashSet();
        var unseen = new WorldGenerator(Config, pool).Generate(0, Splits.TestUnseenSupplier);
        var train = new WorldGenerator(Config, pool).Generate(1, Splits.Train);
        Assert.All(unseen.Documents.Where(d => d.SupplierId is not null), d =>
            Assert.Contains(d.SupplierId!, heldOut)
        );
        Assert.All(train.Documents.Where(d => d.SupplierId is not null), d =>
            Assert.DoesNotContain(d.SupplierId!, heldOut)
        );
    }

    [Fact]
    public void Held_out_families_are_used_only_by_unseen_template_worlds()
    {
        var pool = SupplierPool.Build(Config);
        var held = pool.HeldOutFamilies.ToHashSet();
        var train = new WorldGenerator(Config, pool).Generate(2, Splits.Train);
        Assert.All(train.Documents, d => Assert.DoesNotContain(d.Family, held));
        var unseen = new WorldGenerator(Config, pool).Generate(2, Splits.TestUnseenTemplate);
        Assert.All(unseen.Documents.Where(d => d.Class != DocumentClass.Unknown), d =>
            Assert.Contains(d.Family, held)
        );
    }

    [Fact]
    public void Variety_worlds_use_variety_families_and_leave_other_worlds_alone()
    {
        var pool = SupplierPool.Build(Config);
        var generator = new WorldGenerator(Config, pool);
        var plain = JsonSerializer.Serialize(generator.Generate(2, Splits.Train), Json.Compact);
        var variety = new List<DocumentSpec>();
        for (var i = 10; i < 14; i++)
        {
            var world = generator.Generate(i, Splits.Train, variety: true);
            Assert.Empty(LedgerValidator.Validate(world));
            variety.AddRange(world.Documents);
        }

        var extra = Families.VarietyByClass.Values.SelectMany(f => f).ToHashSet();
        Assert.Contains(variety, d => extra.Contains(d.Family));
        Assert.All(variety, d => Assert.DoesNotContain(d.Family, pool.HeldOutFamilies));
        // A variety world in between does not change a plain world.
        Assert.Equal(
            plain,
            JsonSerializer.Serialize(
                new WorldGenerator(Config, pool).Generate(2, Splits.Train),
                Json.Compact
            )
        );
        // Variety is a train-only notion.
        var test = generator.Generate(3, Splits.TestIid, variety: true);
        Assert.All(test.Documents, d => Assert.DoesNotContain(d.Family, extra));
    }

    [Fact]
    public void Tuning_unknown_worlds_never_use_the_test_unknown_kinds()
    {
        var generator = new WorldGenerator(Config, SupplierPool.Build(Config));
        var tuning = generator.Generate(20, Splits.Calibration, tuningUnknown: true);
        Assert.True(tuning.UnknownOnly);
        Assert.Equal(Splits.Calibration, tuning.Split);
        Assert.All(tuning.Documents, d =>
        {
            Assert.Equal(DocumentClass.Unknown, d.Class);
            Assert.Contains(d.Family, Families.TuningUnknown);
        });
        var test = generator.Generate(21, Splits.TestUnknown);
        Assert.All(test.Documents, d => Assert.DoesNotContain(d.Family, Families.TuningUnknown));
        Assert.Empty(Families.TuningUnknown.Intersect(Families.ByClass[DocumentClass.Unknown]));
    }

    [Fact]
    public void Held_out_families_can_come_from_another_seed()
    {
        var pinned = Config with { Seed = 7, HeldOutFamiliesSeed = Config.Seed };
        Assert.Equal(
            SupplierPool.Build(Config).HeldOutFamilies,
            SupplierPool.Build(pinned).HeldOutFamilies
        );
        Assert.Equal(
            SupplierPool.Build(Config).ValidationFamilies,
            SupplierPool.Build(pinned).ValidationFamilies
        );
    }

    [Fact]
    public async Task Corpus_sized_plans_terminate_and_pass_the_ledger_validator()
    {
        // Regression: a receipt retry reused its random stream and looped forever (world 12
        // of corpus-v1). Plan many corpus-like worlds under a time limit.
        var config = new SynthesisConfig
        {
            Name = "corpus-like",
            Seed = 20261226,
            SplitDocumentTargets = new Dictionary<string, int> { [Splits.Train] = 1 },
        };
        var generator = new WorldGenerator(config, SupplierPool.Build(config));
        var task = Task.Run(() =>
        {
            for (var i = 0; i < 120; i++)
            {
                var world = generator.Generate(i, Splits.Train);
                Assert.Empty(LedgerValidator.Validate(world));
            }
        });
        await task.WaitAsync(TimeSpan.FromSeconds(60)); // throws TimeoutException if planning hangs
    }

    [Fact]
    public void Supplier_names_avoid_the_deny_list()
    {
        var pool = SupplierPool.Build(Config with { SupplierPoolSize = 300 });
        Assert.All(pool.Suppliers, s => Assert.False(Pools.IsDenied(s.Name), s.Name));
        Assert.True(Pools.IsDenied("Musikhaus Thomann GmbH"));
        Assert.False(Pools.IsDenied("Klanghaus Ingold GmbH"));
    }

    [Fact]
    public void Generated_identifiers_have_valid_checksums()
    {
        var world = Generate(4);
        foreach (var p in world.Parties)
        {
            if (p.Account is { } a)
            {
                Assert.True(Iban.IsValid(a.Iban), a.Iban);
            }

            if (p.VatId is { } v)
            {
                Assert.True(GermanVatId.IsValid(v), v);
            }

            if (p.Email is { } e)
            {
                Assert.True(
                    e.EndsWith(".example", StringComparison.Ordinal)
                        || e.EndsWith(".test", StringComparison.Ordinal),
                    e
                );
            }
        }
    }
}

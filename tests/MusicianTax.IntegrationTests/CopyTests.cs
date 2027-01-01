using MusicianTax.Reconciliation;
using MusicianTax.Schema;
using MusicianTax.Tax;

namespace MusicianTax.IntegrationTests;

/// <summary>
/// A degraded copy and its clean original with the shipped reconciler (S33, D45): the case of
/// corpus-v5 validation, where the copy was counted with a VAT of 7,846.00 EUR.
/// </summary>
public class CopyTests
{
    private static readonly string Root = IngestionTests.FindRoot();

    private static Money Eur(long minor) => new(minor, Currency.Eur);

    [Fact]
    public void A_misread_copy_is_grouped_with_its_original_and_the_original_counts()
    {
        var model = Json.Read<ReconcilerModel>(
            Path.Combine(Root, "models", "reconciler", "model.json")
        );
        var mapping = Json.Read<TaxMapping>(Path.Combine(Root, "mappings", "de", "euer-2026.json"));
        var day = new DateOnly(2026, 5, 8);
        var paid = new DateOnly(2026, 5, 11);

        // As the shipped extractor reads them: the copy (smaller id) lost the net, took
        // "7.846" for the VAT and "9.33" for the gross of 49.33.
        var copy = (Net: (Money?)null, Vat: Eur(784600), Gross: Eur(933));
        var original = (Net: (Money?)Eur(4145), Vat: Eur(788), Gross: Eur(4933));
        Evidence[] evidence =
        [
            new("1", "26/355", day, copy.Gross, "Telekommunikation Vogel OHG", "Ivana Schola"),
            new("2", "26/355", day, original.Gross, "Telekommunikation Vogel OHG", "Ivana Scholz"),
        ];
        StatementEntry[] lines =
        [
            new("9#0", paid, Eur(-4933), "Telekommunikation Vogel OHG", "Rechnung 26/355"),
        ];
        var rec = Reconciler.Run(model, evidence, lines);
        Assert.Single(rec.EvidenceGroups);
        var facts = PaymentFacts.Of(rec, lines);
        Assert.Equal(paid, facts["1"].PaymentDate);
        Assert.Equal(facts["1"], facts["2"]);

        DraftItem Item(string id, (Money? Net, Money Vat, Money Gross) a) =>
            new(
                id,
                "expense",
                "office",
                day,
                facts[id].PaymentDate,
                a.Net,
                a.Vat,
                a.Gross,
                true,
                facts[id].Group,
                PaymentStatus.Paid
            );
        var draft = TaxDraftBuilder.Build(
            mapping,
            [Item("1", copy), Item("2", original)],
            includeUnreviewed: false
        );
        var input = Assert.Single(draft.Vat, v => v.Side == "input");
        Assert.Equal(788, input.Vat);
        Assert.Contains(draft.Excluded, e =>
            e.Document == "1" && e.Reason == "same transaction as 2"
        );
    }
}

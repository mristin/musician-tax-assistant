using MusicianTax.Extraction;
using MusicianTax.Schema;
using MusicianTax.Templates;

namespace MusicianTax.UnitTests;

public class TemplateTests
{
    private static IngestedDocument Invoice(
        string date,
        string total,
        double totalY,
        string customer
    ) =>
        ExtractionTests.Doc(
            ("Notenhaus", 0.1, 0.05, 0.15),
            ("Lindenberg", 0.26, 0.05, 0.15),
            (customer, 0.1, 0.12, 0.2),
            ("Rechnungsdatum:", 0.1, 0.2, 0.15),
            (date, 0.3, 0.2, 0.1),
            ("Gesamtbetrag", 0.6, totalY, 0.12),
            (total, 0.8, totalY, 0.08)
        );

    private static DocumentFields Reviewed(IngestedDocument doc) =>
        Fixtures.EmptyFields() with
        {
            DocumentDate = new FieldValue<DateOnly>.Present(
                new DateOnly(2026, 3, 15),
                doc.Words[4].Text,
                [new EvidenceRef(1, doc.Words[4].Box, [doc.Words[4].Id])]
            ),
            GrossTotal = new FieldValue<Money>.Present(
                new Money(11900, Currency.Eur),
                doc.Words[6].Text,
                [new EvidenceRef(1, doc.Words[6].Box, [doc.Words[6].Id])]
            ),
        };

    [Fact]
    public void Fingerprints_round_trip_and_separate_house_styles()
    {
        var a = Fingerprints.Of(Invoice("15.03.2026", "119,00", 0.8, "Kundin"));
        var b = Fingerprints.Of(Invoice("02.04.2026", "59,50", 0.85, "Kunde"));
        var other = Fingerprints.Of(
            ExtractionTests.Doc(
                ("Hotel", 0.1, 0.05, 0.1),
                ("Folio", 0.3, 0.05, 0.1),
                ("Zimmer", 0.1, 0.3, 0.1)
            )
        );
        Assert.Equal(a.Words, Fingerprint.Decode(a.Encode()).Words);
        Assert.Equal(a.LayoutHash, Fingerprint.Decode(a.Encode()).LayoutHash);
        var weights = new WordWeights([a, b, other, other]);
        Assert.True(Fingerprints.Similarity(a, b, weights) > 0.55);
        Assert.True(Fingerprints.Similarity(a, other, weights) < 0.55);
        Assert.Equal([0, 0, 2], Fingerprints.Cluster([a, b, other], 0.55));
    }

    [Fact]
    public void A_learned_template_finds_values_after_the_same_labels()
    {
        var reviewed = Invoice("15.03.2026", "119,00", 0.8, "Kundin");
        var g0 = GraphBuilder.Build(reviewed, null, "invoice");
        var template = TemplateLearner.Learn(
            g0,
            Reviewed(reviewed),
            reviewed.SourceSha256,
            Fingerprints.Of(reviewed)
        );
        Assert.Equal(1, template.Version);
        var date = Assert.Single(template.Rules, r => r.Field == "document_date");
        Assert.Equal(AnchorKind.Left, date.Kind);

        // The total moved down (a longer table); the labels are the same.
        var next = Invoice("02.04.2026", "59,50", 0.86, "Kunde");
        var g1 = GraphBuilder.Build(next, null, "invoice");
        var located = TemplateLearner.Locate(g1, template);
        Assert.Equal(
            "02.04.2026",
            string.Join(" ", located["document_date"].Select(i => g1.Words[i].Text))
        );
        Assert.Equal(
            "59,50",
            string.Join(" ", located["gross_total"].Select(i => g1.Words[i].Text))
        );

        // Adjusted probabilities make the decoder read exactly these words.
        var uniform = new float[g1.Count * Tags.Names.Count];
        for (var i = 0; i < g1.Count; i++)
        {
            uniform[(i * Tags.Names.Count) + Tags.Index(Tags.Outside)] = 1;
        }

        var p = TemplateLearner.Adjust(g1, uniform, located);
        var fields = Decoder.Decode(g1, p, null, next.Words, null).Fields;
        Assert.Equal(
            new DateOnly(2026, 4, 2),
            Assert.IsType<FieldValue<DateOnly>.Present>(fields.DocumentDate).Value
        );
        Assert.Equal(5950, Assert.IsType<FieldValue<Money>.Present>(fields.GrossTotal).Value.Minor);

        // A second review that changes nothing keeps the version.
        var again = TemplateLearner.Learn(
            g0,
            Reviewed(reviewed),
            "other",
            Fingerprints.Of(reviewed),
            template
        );
        Assert.Equal(1, again.Version);
        Assert.Equal(2, again.LearnedFrom.Count);
    }

    [Fact]
    public void Corrected_fields_with_a_rule_are_remembered_for_the_adaptive_policy()
    {
        var reviewed = Invoice("15.03.2026", "119,00", 0.8, "Kundin");
        var g = GraphBuilder.Build(reviewed, null, "invoice");
        var first = TemplateLearner.Learn(
            g,
            Reviewed(reviewed),
            reviewed.SourceSha256,
            Fingerprints.Of(reviewed),
            modelErrors: ["gross_total", "no_such_rule"]
        );
        Assert.Equal(["gross_total"], first.OverrideFields);
        var second = TemplateLearner.Learn(
            g,
            Reviewed(reviewed),
            "other",
            Fingerprints.Of(reviewed),
            first,
            modelErrors: ["document_date"]
        );
        Assert.Equal(["document_date", "gross_total"], second.OverrideFields);
    }
}

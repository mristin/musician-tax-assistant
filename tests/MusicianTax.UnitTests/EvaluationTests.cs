using MusicianTax.Evaluation;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class EvaluationTests
{
    private static TokenAnnotation Token(
        string text,
        double x0,
        double x1,
        Visibility visibility = Visibility.Visible
    ) =>
        new()
        {
            Id = "d:p1:t" + text,
            Page = 1,
            Text = text,
            Box = new BBox(x0, 0.1, x1, 0.12),
            Role = TokenRole.Value,
            Visibility = visibility,
        };

    private static PredictedWord Word(string text, double x0, double x1) =>
        new(text, new BBox(x0, 0.1, x1, 0.12), 1);

    [Theory]
    [InlineData("", "", 0)]
    [InlineData("abc", "", 3)]
    [InlineData("kitten", "sitting", 3)]
    [InlineData("Straße", "Strasse", 2)]
    public void Levenshtein(string a, string b, int expected) =>
        Assert.Equal(expected, TextMetrics.Levenshtein(a, b));

    [Fact]
    public void Perfect_prediction_scores_zero_errors_and_full_recall()
    {
        var counts = PageMatcher.Score(
            [Token("Summe", 0.1, 0.2), Token("12,50", 0.25, 0.3)],
            [Word("Summe", 0.1, 0.2), Word("12,50", 0.25, 0.3)]
        );
        var v = counts.Buckets[Bucket.Visible];
        Assert.Equal(10, v.Chars);
        Assert.Equal(0, v.CharEdits);
        Assert.Equal(0, v.WordEdits);
        Assert.Equal(2, v.BoxHits);
        Assert.Equal(2, v.ExactWords);
    }

    [Fact]
    public void A_merged_word_costs_no_characters_but_one_word()
    {
        var counts = PageMatcher.Score(
            [Token("12,50", 0.1, 0.16), Token("EUR", 0.165, 0.2)],
            [Word("12,50EUR", 0.1, 0.2)]
        );
        var v = counts.Buckets[Bucket.Visible];
        Assert.Equal(0, v.CharEdits);
        Assert.Equal(2, v.WordEdits);
        Assert.Equal(1, v.BoxHits);
    }

    [Fact]
    public void Missed_tokens_and_inserted_words_count_as_errors()
    {
        var counts = PageMatcher.Score([Token("Summe", 0.1, 0.2)], [Word("noise", 0.5, 0.6)]);
        var v = counts.Buckets[Bucket.Visible];
        Assert.Equal(5 + 5, v.CharEdits);
        Assert.Equal(5, counts.InsertedChars);
        Assert.Equal(0, v.BoxHits);
    }

    [Fact]
    public void Decorative_rules_are_left_out_and_counted()
    {
        Assert.True(PageMatcher.IsRule("-----"));
        Assert.True(PageMatcher.IsRule("==="));
        Assert.False(PageMatcher.IsRule("--"));
        Assert.False(PageMatcher.IsRule("-12,50"));
        var counts = PageMatcher.Score(
            [Token("Summe", 0.1, 0.2), Token("-------", 0.3, 0.6)],
            [Word("Summe", 0.1, 0.2)]
        );
        Assert.Equal(0, counts.Buckets[Bucket.Visible].CharEdits);
        Assert.Equal(1, counts.Buckets[Bucket.Visible].Tokens);
        Assert.Equal(1, counts.RuleTokens);
    }

    [Fact]
    public void Words_on_degraded_tokens_are_judged_in_their_own_bucket()
    {
        var counts = PageMatcher.Score(
            [Token("Summe", 0.1, 0.2, Visibility.Degraded)],
            [Word("5umme", 0.1, 0.2)]
        );
        Assert.Equal(0, counts.Buckets[Bucket.Visible].Chars);
        Assert.Equal(0, counts.Buckets[Bucket.Visible].CharEdits);
        Assert.Equal(1, counts.Buckets[Bucket.Degraded].CharEdits);
        Assert.Equal(0, counts.InsertedChars);
    }

    [Fact]
    public void Field_comparison_scores_only_present_fields_and_compares_numbers_by_value()
    {
        var expected = new DocumentFieldsBuilder()
            .With(gross: new Money(1000, Currency.Eur), qty: 1.5m)
            .Build();
        var predicted = new DocumentFieldsBuilder()
            .With(gross: new Money(1000, Currency.Eur), qty: 1.50m, number: "X")
            .Build();
        var outcomes = FieldComparer.Compare(expected, predicted);
        Assert.Equal(["gross_total", "line_items[].quantity"], outcomes.Select(o => o.Path));
        Assert.All(outcomes, o => Assert.True(o.Correct));

        var wrong = new DocumentFieldsBuilder()
            .With(gross: new Money(1001, Currency.Eur), qty: 1.5m)
            .Build();
        Assert.Contains(FieldComparer.Compare(expected, wrong), o =>
            o.Path == "gross_total" && !o.Correct
        );
    }

    /// <summary>Builds small <see cref="DocumentFields"/> for tests.</summary>
    private sealed class DocumentFieldsBuilder
    {
        private Money? _gross;
        private decimal? _qty;
        private string? _number;

        public DocumentFieldsBuilder With(
            Money? gross = null,
            decimal? qty = null,
            string? number = null
        )
        {
            (_gross, _qty, _number) = (gross, qty, number);
            return this;
        }

        public DocumentFields Build()
        {
            static FieldValue<T> P<T>(T v) => new FieldValue<T>.Present(v, v?.ToString() ?? "", []);
            return new DocumentFields
            {
                DocumentNumber = _number is { } n ? P(n) : FieldValue<string>.AbsentValue,
                DocumentDate = FieldValue<DateOnly>.AbsentValue,
                ServicePeriodStart = FieldValue<DateOnly>.AbsentValue,
                ServicePeriodEnd = FieldValue<DateOnly>.AbsentValue,
                DueDate = FieldValue<DateOnly>.AbsentValue,
                IssuerName = FieldValue<string>.AbsentValue,
                IssuerVatId = FieldValue<string>.AbsentValue,
                IssuerTaxNumber = FieldValue<string>.AbsentValue,
                IssuerIban = FieldValue<string>.AbsentValue,
                RecipientName = FieldValue<string>.AbsentValue,
                Currency = FieldValue<string>.AbsentValue,
                NetTotal = FieldValue<Money>.AbsentValue,
                VatTotal = FieldValue<Money>.AbsentValue,
                GrossTotal = _gross is { } g ? P(g) : FieldValue<Money>.AbsentValue,
                PrintedVatTreatment = FieldValue<string>.AbsentValue,
                PaymentReference = FieldValue<string>.AbsentValue,
                LineItems = _qty is { } q
                    ?
                    [
                        new LineItemFields
                        {
                            Description = FieldValue<string>.AbsentValue,
                            Quantity = P(q),
                            UnitPrice = FieldValue<decimal>.AbsentValue,
                            VatRate = FieldValue<decimal>.AbsentValue,
                            LineTotal = FieldValue<Money>.AbsentValue,
                        },
                    ]
                    : [],
                VatBreakdown = [],
                AccountIban = FieldValue<string>.NotApplicableValue,
                OpeningBalance = FieldValue<Money>.NotApplicableValue,
                ClosingBalance = FieldValue<Money>.NotApplicableValue,
                StatementLines = [],
            };
        }
    }
}

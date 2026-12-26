using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class ChecksumTests
{
    [Theory]
    [InlineData("DE89 3704 0044 0532 0130 00", true)]
    [InlineData("DE89370400440532013000", true)]
    [InlineData("DE88370400440532013000", false)]
    [InlineData("GB82 WEST 1234 5698 7654 32", true)]
    [InlineData("CH93 0076 2011 6238 5295 7", true)]
    [InlineData("XX", false)]
    public void Iban_checksum(string iban, bool valid) => Assert.Equal(valid, Iban.IsValid(iban));

    [Fact]
    public void Built_german_iban_is_valid()
    {
        var iban = Iban.BuildGerman("37040044", "0532013000");
        Assert.Equal("DE89370400440532013000", iban);
        Assert.Equal("DE89 3704 0044 0532 0130 00", Iban.Format(iban));
    }

    [Theory]
    [InlineData("DE136695976", true)]
    [InlineData("DE136695977", false)]
    [InlineData("DE036695976", false)]
    public void German_vat_id_checksum(string id, bool valid) =>
        Assert.Equal(valid, GermanVatId.IsValid(id));

    [Fact]
    public void Built_vat_ids_are_valid()
    {
        for (var i = 10_000_000; i < 10_000_000 + 500; i++)
        {
            Assert.True(
                GermanVatId.IsValid(
                    GermanVatId.Build(i.ToString(System.Globalization.CultureInfo.InvariantCulture))
                )
            );
        }
    }
}

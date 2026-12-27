using MusicianTax.Features;
using MusicianTax.Schema;

namespace MusicianTax.UnitTests;

public class UnicodeNormalizerTests
{
    [Theory]
    [InlineData("Gebu\u0308hr", "Gebühr")]
    [InlineData("Ca\u0301fe\u0301", "Cáfé")]
    [InlineData("\u212B", "\u00C5")] // Angstrom sign is a singleton
    [InlineData("\u1E0B\u0323", "\u1E0D\u0307")] // reordering, then composition
    [InlineData("\u1100\u1161\u11A8", "\uAC01")] // Hangul
    [InlineData("\uFB01nanz", "\uFB01nanz")] // NFC keeps ligatures
    [InlineData("plain ASCII", "plain ASCII")]
    public void Nfc(string input, string expected) =>
        Assert.Equal(expected, UnicodeNormalizer.ToNfc(input));

    [Theory]
    [InlineData("\uFB01nanzamt", "finanzamt")]
    [InlineData("\uFB00\uFB02", "fffl")]
    [InlineData("\uFF21\uFF22\uFF23", "ABC")]
    [InlineData("\u00BD", "1\u20442")]
    [InlineData("10\u00A0\u20AC", "10 \u20AC")]
    [InlineData("Stra\u00DFe", "Stra\u00DFe")]
    [InlineData("\U0001D400", "A")] // mathematical bold capital A, outside the BMP
    public void Nfkc(string input, string expected) =>
        Assert.Equal(expected, UnicodeNormalizer.ToNfkc(input));

    [Fact]
    public void Nfd_decomposes_precomposed_letters() =>
        Assert.Equal("U\u0308", UnicodeNormalizer.ToNfd("Ü"));

    [Fact]
    public void Fold_handles_ligatures_and_decomposed_accents()
    {
        Assert.Equal(TextNormalizer.Fold("Gebühr"), TextNormalizer.Fold("Gebu\u0308hr"));
        Assert.Equal("finanzamt", TextNormalizer.Fold("\uFB01nanzamt"));
    }
}

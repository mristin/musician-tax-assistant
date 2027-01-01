using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicianTax.Dataset;

/// <summary>
/// Embeds CII XML into a PDF (ZUGFeRD-like hybrid) with an incremental update: the original
/// bytes stay unchanged, and an appended section adds the embedded file, its file
/// specification, a catalog with <c>/Names /EmbeddedFiles</c> and <c>/AF</c>, a
/// cross-reference section and a trailer that points back to the original one. PDF/A-3
/// conformance (XMP metadata, output intent) is not claimed. The output depends only on its
/// inputs, so it is reproducible.
/// </summary>
public static partial class HybridPdf
{
    public const string AttachmentName = "factur-x.xml";

    public static byte[] Embed(byte[] pdf, byte[] xml)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var trailerAt = text.LastIndexOf("trailer", StringComparison.Ordinal);
        if (trailerAt < 0)
        {
            throw new FormatException(
                "The PDF has no classic trailer (cross-reference streams are not supported)."
            );
        }

        var trailer = text[trailerAt..];
        var size = Int(SizePattern(), trailer);
        var root = Int(RootPattern(), trailer);
        var info = InfoPattern().Match(trailer) is { Success: true } m
            ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)
            : (int?)null;
        var startXref = Int(StartXrefPattern(), trailer);

        var catalogMatch = new Regex(
            $@"(?:^|\n){root} 0 obj\s*(<<.*?>>)\s*endobj",
            RegexOptions.Singleline
        ).Match(text);
        if (!catalogMatch.Success)
        {
            throw new FormatException($"Catalog object {root} not found.");
        }

        var catalog = catalogMatch.Groups[1].Value;
        if (
            catalog.Contains("/Names", StringComparison.Ordinal)
            || catalog.Contains("/AF", StringComparison.Ordinal)
        )
        {
            throw new FormatException("The catalog already has /Names or /AF.");
        }

        var fileObj = size;
        var specObj = size + 1;
        var offsets = new SortedDictionary<int, long>();
        var output = new MemoryStream();
        output.Write(pdf);
        if (pdf.Length > 0 && pdf[^1] != (byte)'\n')
        {
            output.WriteByte((byte)'\n');
        }

        void Write(string s) => output.Write(Encoding.Latin1.GetBytes(s));

        offsets[fileObj] = output.Position;
        Write(
            $"{fileObj} 0 obj\n<</Type /EmbeddedFile /Subtype /text#2Fxml /Params <</Size {xml.Length}>> /Length {xml.Length}>>\nstream\n"
        );
        output.Write(xml);
        Write("\nendstream\nendobj\n");

        offsets[specObj] = output.Position;
        Write(
            $"{specObj} 0 obj\n<</Type /Filespec /F ({AttachmentName}) /UF ({AttachmentName}) /Desc (Factur-X/ZUGFeRD-like invoice data, synthetic) /AFRelationship /Alternative /EF <</F {fileObj} 0 R /UF {fileObj} 0 R>>>>\nendobj\n"
        );

        offsets[root] = output.Position;
        var newCatalog =
            catalog[..catalog.LastIndexOf(">>", StringComparison.Ordinal)]
            + $"\n/Names <</EmbeddedFiles <</Names [({AttachmentName}) {specObj} 0 R]>>>>\n/AF [{specObj} 0 R]>>";
        Write($"{root} 0 obj\n{newCatalog}\nendobj\n");

        var xrefAt = output.Position;
        var sb = new StringBuilder("xref\n");
        // Subsections of consecutive object numbers.
        var numbers = offsets.Keys.ToList();
        for (var i = 0; i < numbers.Count; )
        {
            var j = i;
            while (j + 1 < numbers.Count && numbers[j + 1] == numbers[j] + 1)
            {
                j++;
            }

            sb.Append(CultureInfo.InvariantCulture, $"{numbers[i]} {j - i + 1}\n");
            for (var k = i; k <= j; k++)
            {
                sb.Append(CultureInfo.InvariantCulture, $"{offsets[numbers[k]]:D10} 00000 n\r\n");
            }

            i = j + 1;
        }

        sb.Append(CultureInfo.InvariantCulture, $"trailer\n<</Size {size + 2}\n/Root {root} 0 R\n");
        if (info is { } infoObj)
        {
            sb.Append(CultureInfo.InvariantCulture, $"/Info {infoObj} 0 R\n");
        }

        sb.Append(
            CultureInfo.InvariantCulture,
            $"/Prev {startXref}>>\nstartxref\n{xrefAt}\n%%EOF\n"
        );
        Write(sb.ToString());
        return output.ToArray();
    }

    private static int Int(Regex r, string s)
    {
        var m = r.Match(s);
        return m.Success
            ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)
            : throw new FormatException($"Trailer lacks {r}.");
    }

    [GeneratedRegex(@"/Size\s+(\d+)")]
    private static partial Regex SizePattern();

    [GeneratedRegex(@"/Root\s+(\d+)\s+0\s+R")]
    private static partial Regex RootPattern();

    [GeneratedRegex(@"/Info\s+(\d+)\s+0\s+R")]
    private static partial Regex InfoPattern();

    [GeneratedRegex(@"startxref\s+(\d+)")]
    private static partial Regex StartXrefPattern();
}

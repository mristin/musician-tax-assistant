using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace MusicianTax.Archive;

/// <summary>CSV and XLSX export (DESIGN.md §7.10.4), safe against formula injection.</summary>
public static class Exporter
{
    /// <summary>
    /// A cell a spreadsheet would read as a formula (starting with = + - @, tab or carriage
    /// return) gets a leading apostrophe. Numbers are written as numbers, so a negative
    /// amount stays a number.
    /// </summary>
    public static string Escape(string text) =>
        text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + text : text;

    public static string Csv(IReadOnlyList<string> header, IEnumerable<IReadOnlyList<object?>> rows)
    {
        var sb = new StringBuilder();
        void Line(IEnumerable<object?> cells)
        {
            sb.Append(string.Join(",", cells.Select(Cell)));
            sb.Append("\r\n");
        }

        Line(header);
        foreach (var r in rows)
        {
            Line(r);
        }

        return sb.ToString();
    }

    private static string Cell(object? v)
    {
        var s = v switch
        {
            null => "",
            decimal d => d.ToString(CultureInfo.InvariantCulture),
            double d => d.ToString("R", CultureInfo.InvariantCulture),
            int i => i.ToString(CultureInfo.InvariantCulture),
            bool b => b ? "true" : "false",
            _ => Escape(Convert.ToString(v, CultureInfo.InvariantCulture) ?? ""),
        };
        return s.IndexOfAny([',', '"', '\r', '\n']) >= 0
            ? "\"" + s.Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : s;
    }

    /// <summary>A minimal one-sheet workbook (SpreadsheetML, inline strings), deterministic bytes.</summary>
    public static byte[] Xlsx(
        IReadOnlyList<string> header,
        IEnumerable<IReadOnlyList<object?>> rows
    )
    {
        var sheet = new StringBuilder();
        sheet.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sheet.Append(
            "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>"
        );
        var r = 1;
        foreach (var row in new[] { header.Cast<object?>().ToList() }.Concat(rows))
        {
            sheet.Append(CultureInfo.InvariantCulture, $"<row r=\"{r}\">");
            foreach (var v in row)
            {
                switch (v)
                {
                    case null:
                        sheet.Append("<c/>");
                        break;
                    case decimal or double or int:
                        sheet
                            .Append("<c><v>")
                            .Append(Convert.ToString(v, CultureInfo.InvariantCulture))
                            .Append("</v></c>");
                        break;
                    default:
                        var text = Escape(Convert.ToString(v, CultureInfo.InvariantCulture) ?? "");
                        sheet
                            .Append("<c t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                            .Append(SecurityElement.Escape(text))
                            .Append("</t></is></c>");
                        break;
                }
            }

            sheet.Append("</row>");
            r++;
        }

        sheet.Append("</sheetData></worksheet>");
        var files = new (string Name, string Content)[]
        {
            (
                "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>"
            ),
            (
                "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>"
            ),
            (
                "xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Belege\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>"
            ),
            (
                "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>"
            ),
            ("xl/worksheets/sheet1.xml", sheet.ToString()),
        };
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in files)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var s = entry.Open();
                s.Write(Encoding.UTF8.GetBytes(content));
            }
        }

        return ms.ToArray();
    }
}

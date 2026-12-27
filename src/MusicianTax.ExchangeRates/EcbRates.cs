using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using MusicianTax.Schema;

namespace MusicianTax.ExchangeRates;

/// <summary>
/// The euro foreign exchange reference rates of the European Central Bank: parsing their
/// published XML and merging it into a local <see cref="ExchangeRateSet"/>. Pure: no I/O
/// except what the caller hands in.
/// </summary>
public static class EcbRates
{
    /// <summary>The attribution the ECB asks for; written into every table built from its data.</summary>
    public const string Source =
        "European Central Bank, euro foreign exchange reference rates (for information purposes only)";

    /// <summary>Today's fixing (published around 16:00 CET on TARGET working days).</summary>
    public const string DailyUrl = "https://www.ecb.europa.eu/stats/eurofxref/eurofxref-daily.xml";

    /// <summary>The last 90 days.</summary>
    public const string NinetyDaysUrl =
        "https://www.ecb.europa.eu/stats/eurofxref/eurofxref-hist-90d.xml";

    /// <summary>The full history since 1999 (zipped XML).</summary>
    public const string HistoryZipUrl =
        "https://www.ecb.europa.eu/stats/eurofxref/eurofxref-hist.zip";

    /// <summary>Parse an ECB <c>eurofxref</c> XML document (daily, 90 days or full history).</summary>
    public static IReadOnlyList<DailyRates> Parse(string xml)
    {
        var doc = XDocument.Parse(xml);
        var days = new List<DailyRates>();
        foreach (
            var day in doc.Descendants()
                .Where(e => e.Name.LocalName == "Cube" && e.Attribute("time") is not null)
        )
        {
            var date = DateOnly.ParseExact(
                day.Attribute("time")!.Value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture
            );
            var rates = new SortedDictionary<string, decimal>(StringComparer.Ordinal);
            foreach (var cube in day.Elements().Where(e => e.Name.LocalName == "Cube"))
            {
                var currency = cube.Attribute("currency")?.Value;
                var rate = cube.Attribute("rate")?.Value;
                if (
                    currency is { Length: 3 }
                    && decimal.TryParse(
                        rate,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out var r
                    )
                    && r > 0
                )
                {
                    rates[currency] = r;
                }
            }

            if (rates.Count > 0)
            {
                days.Add(new DailyRates(date, rates));
            }
        }

        return [.. days.OrderBy(d => d.Date)];
    }

    /// <summary>Extract the XML of the zipped full history.</summary>
    public static string Unzip(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        var entry = archive.Entries.FirstOrDefault(e =>
            e.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
        ) ?? throw new InvalidDataException("The ECB archive contains no XML file.");
        using var reader = new StreamReader(entry.Open());
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Merge fetched days into an existing table; a fetched day replaces a stored one (the
    /// ECB does not revise fixings, so this only matters for a corrupted cache).
    /// </summary>
    public static ExchangeRateSet Merge(
        ExchangeRateSet? existing,
        IEnumerable<DailyRates> fetched,
        DateOnly retrievedOn
    )
    {
        var byDate = new SortedDictionary<DateOnly, DailyRates>();
        foreach (var d in existing?.Days ?? [])
        {
            byDate[d.Date] = d;
        }

        foreach (var d in fetched)
        {
            byDate[d.Date] = d;
        }

        return new ExchangeRateSet
        {
            Source = Source,
            RetrievedOn = retrievedOn,
            Days = [.. byDate.Values],
        };
    }
}

namespace MusicianTax.ExchangeRates;

/// <summary>
/// The only network access of the application (DESIGN.md D27): downloads the ECB reference
/// rates when the user runs <c>mtax fx fetch</c>. It sends no document data, no identifiers
/// and no cookies; the request carries only a generic user agent. Nothing calls it on its
/// own, and every other part of the application works offline.
/// </summary>
public sealed class EcbClient : IDisposable
{
    private readonly HttpClient _http;

    public EcbClient(TimeSpan? timeout = null)
    {
        _http = new HttpClient(new HttpClientHandler { UseCookies = false })
        {
            Timeout = timeout ?? TimeSpan.FromSeconds(30),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("musician-tax-assistant");
    }

    /// <summary>Today's fixing.</summary>
    public async Task<string> DailyAsync(CancellationToken ct = default) =>
        await _http.GetStringAsync(new Uri(EcbRates.DailyUrl), ct).ConfigureAwait(false);

    /// <summary>The last 90 days.</summary>
    public async Task<string> NinetyDaysAsync(CancellationToken ct = default) =>
        await _http.GetStringAsync(new Uri(EcbRates.NinetyDaysUrl), ct).ConfigureAwait(false);

    /// <summary>The full history since 1999, unzipped.</summary>
    public async Task<string> HistoryAsync(CancellationToken ct = default) =>
        EcbRates.Unzip(
            await _http.GetByteArrayAsync(new Uri(EcbRates.HistoryZipUrl), ct).ConfigureAwait(false)
        );

    /// <summary>Today's date (UTC), recorded as the retrieval day of the cache.</summary>
    public static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    public void Dispose() => _http.Dispose();
}

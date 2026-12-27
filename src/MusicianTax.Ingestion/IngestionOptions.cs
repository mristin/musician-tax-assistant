namespace MusicianTax.Ingestion;

/// <summary>Resource limits for untrusted input (DESIGN.md §2, §7.3.7).</summary>
public sealed record IngestionLimits
{
    public long MaxFileBytes { get; init; } = 50L * 1024 * 1024;

    public int MaxPages { get; init; } = 200;

    /// <summary>Maximum pixels of one rendered page.</summary>
    public long MaxPagePixels { get; init; } = 40_000_000;

    public long MaxXmlBytes { get; init; } = 5L * 1024 * 1024;

    /// <summary>
    /// Time budget per page, checked between stages (a running stage is not killed). OCR of a
    /// dense A4 page takes about 15–20 s on one core of a laptop CPU. The limit makes results
    /// depend on machine load, so evaluations switch it off (<see cref="TimeSpan.MaxValue"/>).
    /// </summary>
    public TimeSpan PageTimeout { get; init; } = TimeSpan.FromSeconds(120);
}

/// <summary>Options of one ingestion run.</summary>
public sealed record IngestionOptions
{
    public IngestionLimits Limits { get; init; } = new();

    /// <summary>
    /// A page whose text layer has fewer letters than this, but which carries images, is
    /// treated as a scan and goes through OCR.
    /// </summary>
    public int MinTextChars { get; init; } = 8;

    /// <summary>Resolution at which raster pages are rendered for OCR.</summary>
    public int OcrDpi { get; init; } = 200;

    /// <summary>The OCR engine; null skips OCR (raster pages then have no words).</summary>
    public Ocr.IOcrEngine? Ocr { get; init; }
}

/// <summary>The input violates a limit or cannot be read. The message never quotes document content.</summary>
public sealed class IngestionException(string message, Exception? inner = null)
    : Exception(message, inner);

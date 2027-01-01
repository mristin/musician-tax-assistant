using MusicianTax.Ingestion.Pdf;
using MusicianTax.Schema;

namespace MusicianTax.Ingestion.Ocr;

/// <summary>
/// A word found by OCR. The quad is in pixels of the rendered page (origin top-left, y
/// down): top-left, top-right, bottom-right, bottom-left along the reading direction.
/// </summary>
public sealed record OcrWord(
    string Text,
    Point2 P0,
    Point2 P1,
    Point2 P2,
    Point2 P3,
    double Confidence
);

/// <summary>An OCR engine that runs in-process and offline.</summary>
public interface IOcrEngine
{
    /// <summary>A short identity of the engine, its models and settings (part of the pipeline version).</summary>
    string Name { get; }

    /// <summary>The words of a rendered page. Must be safe to call from several threads.</summary>
    IReadOnlyList<OcrWord> Recognize(RenderedPage page, CancellationToken cancellationToken);
}

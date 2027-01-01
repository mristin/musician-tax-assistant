using MusicianTax.Schema;
using UglyToad.PdfPig;

namespace MusicianTax.Rendering;

/// <summary>
/// Verifies native PDF pages against their token annotations with PdfPig (DESIGN.md §6.8):
/// every annotated token must match the extracted letters (same text, IoU ≥ 0.9), and no
/// extracted text may be left unannotated.
/// </summary>
public static class PdfVerifier
{
    public const double MinIoU = 0.9;

    /// <summary>
    /// Edge tolerance in points. PDF width arrays store glyph advances in integer 1/1000 em,
    /// so extracted positions drift by a fraction of a point along a line; for one-letter
    /// tokens this alone can push the IoU below 0.9. A token passes if its IoU is at least
    /// <see cref="MinIoU"/> or every edge is within this tolerance.
    /// </summary>
    public const double EdgeTolerancePt = 0.6;

    /// <summary>The problems found; empty if the PDF agrees with the annotation.</summary>
    public static IReadOnlyList<string> Verify(byte[] pdf, DocumentAnnotation annotation)
    {
        var problems = new List<string>();
        using var doc = PdfDocument.Open(pdf);
        if (doc.NumberOfPages != annotation.Pages.Count)
        {
            return
            [
                $"{annotation.DocumentId}: PDF has {doc.NumberOfPages} pages, annotation {annotation.Pages.Count}",
            ];
        }

        foreach (var pageAnn in annotation.Pages.Where(p => p.Kind == PageKind.Native))
        {
            var page = doc.GetPage(pageAnn.Index);
            var w = page.Width;
            var h = page.Height;
            var letters = page
                .Letters.Where(l => !string.IsNullOrWhiteSpace(l.Value))
                .Select(l =>
                {
                    var r = l.GlyphRectangleLoose;
                    var box = PdfCoordinates.FromPdfUserSpace(
                        r.Left,
                        r.Bottom,
                        r.Right,
                        r.Top,
                        w,
                        h
                    );
                    return (
                        l.Value,
                        Box: box,
                        Cx: (box.X0 + box.X1) / 2,
                        Cy: (box.Y0 + box.Y1) / 2
                    );
                })
                .ToList();
            var used = new bool[letters.Count];
            foreach (var token in annotation.Tokens.Where(t => t.Page == pageAnn.Index))
            {
                var b = token.Box;
                var idx = new List<int>();
                for (var i = 0; i < letters.Count; i++)
                {
                    var l = letters[i];
                    if (!used[i] && l.Cx >= b.X0 && l.Cx <= b.X1 && l.Cy >= b.Y0 && l.Cy <= b.Y1)
                    {
                        idx.Add(i);
                    }
                }

                var text = string.Concat(
                    idx.OrderBy(i => letters[i].Cx).Select(i => letters[i].Value)
                );
                if (text != token.Text)
                {
                    problems.Add($"{token.Id}: PDF text '{text}' != token '{token.Text}'");
                    continue;
                }

                foreach (var i in idx)
                {
                    used[i] = true;
                }

                var union = BBox.UnionAll(idx.Select(i => letters[i].Box));
                var iou = union.IoU(b);
                var edgesClose =
                    Math.Abs(union.X0 - b.X0) * w <= EdgeTolerancePt
                    && Math.Abs(union.X1 - b.X1) * w <= EdgeTolerancePt
                    && Math.Abs(union.Y0 - b.Y0) * h <= EdgeTolerancePt
                    && Math.Abs(union.Y1 - b.Y1) * h <= EdgeTolerancePt;
                if (iou < MinIoU && !edgesClose)
                {
                    problems.Add(
                        $"{token.Id}: IoU {iou:F3} < {MinIoU} for '{token.Text}' tok=({b.X0 * w:F2},{b.Y0 * h:F2},{b.X1 * w:F2},{b.Y1 * h:F2}) pdf=({union.X0 * w:F2},{union.Y0 * h:F2},{union.X1 * w:F2},{union.Y1 * h:F2})"
                    );
                }
            }

            var extra = Enumerable.Range(0, letters.Count).Count(i => !used[i]);
            if (extra > 0)
            {
                problems.Add(
                    $"{annotation.DocumentId} p{pageAnn.Index}: {extra} extracted letters are not covered by any token"
                );
            }
        }

        return problems;
    }
}

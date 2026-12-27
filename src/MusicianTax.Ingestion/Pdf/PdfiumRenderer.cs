using System.Runtime.InteropServices;

namespace MusicianTax.Ingestion.Pdf;

/// <summary>A rendered page: BGRA pixels (premultiplied, rows top to bottom, white background).</summary>
public sealed class RenderedPage(int width, int height, byte[] bgra)
{
    public int Width { get; } = width;

    public int Height { get; } = height;

    public byte[] Bgra { get; } = bgra;

    /// <summary>The page as PNG (lossless).</summary>
    public byte[] EncodePng()
    {
        var info = new SkiaSharp.SKImageInfo(
            Width,
            Height,
            SkiaSharp.SKColorType.Bgra8888,
            SkiaSharp.SKAlphaType.Premul
        );
        using var bmp = new SkiaSharp.SKBitmap(info);
        Bgra.AsSpan().CopyTo(bmp.GetPixelSpan());
        using var data = bmp.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }
}

/// <summary>
/// Renders PDF pages with PDFium as they are displayed (crop box and rotation applied).
/// Adapted from hajde-ano's <c>PdfPageRenderer</c> (same author, MIT). Works in memory only.
/// PDFium is not thread-safe, so every call goes through one global lock.
/// </summary>
public sealed partial class PdfiumRenderer : IDisposable
{
    private static readonly Lock Gate = new();
    private static bool _initialized;

    private readonly IntPtr _data;
    private IntPtr _document;

    private PdfiumRenderer(IntPtr data, IntPtr document, int pageCount)
    {
        _data = data;
        _document = document;
        PageCount = pageCount;
    }

    public int PageCount { get; }

    /// <summary>Open a PDF. Throws <see cref="IngestionException"/> if PDFium cannot read it.</summary>
    public static PdfiumRenderer Open(byte[] pdf)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        lock (Gate)
        {
            if (!_initialized)
            {
                FPDF_InitLibrary();
                _initialized = true;
            }

            // PDFium reads from the buffer as long as the document is open.
            var data = Marshal.AllocHGlobal(Math.Max(1, pdf.Length));
            Marshal.Copy(pdf, 0, data, pdf.Length);
            var document = FPDF_LoadMemDocument64(data, (nuint)pdf.Length, null);
            if (document == IntPtr.Zero)
            {
                var error = FPDF_GetLastError();
                Marshal.FreeHGlobal(data);
                throw new IngestionException(
                    error == 4
                        ? "The PDF is protected by a password."
                        : $"The PDF cannot be rendered (PDFium error {error})."
                );
            }

            return new PdfiumRenderer(data, document, FPDF_GetPageCount(document));
        }
    }

    /// <summary>Size of the displayed page (after rotation) in points.</summary>
    public (double Width, double Height) PageSize(int page)
    {
        lock (Gate)
        {
            var handle = LoadPage(page);
            try
            {
                return (FPDF_GetPageWidthF(handle), FPDF_GetPageHeightF(handle));
            }
            finally
            {
                FPDF_ClosePage(handle);
            }
        }
    }

    /// <summary>
    /// The pixel size of a page at <paramref name="dpi"/>, reduced so that it has at most
    /// <paramref name="maxPixels"/> pixels.
    /// </summary>
    public static (int Width, int Height, double Dpi) PixelSize(
        double widthPt,
        double heightPt,
        double dpi,
        long maxPixels
    )
    {
        var scale = dpi / 72.0;
        var w = widthPt * scale;
        var h = heightPt * scale;
        if (w * h > maxPixels)
        {
            var f = Math.Sqrt(maxPixels / (w * h));
            (w, h, dpi) = (w * f, h * f, dpi * f);
        }

        return (Math.Max(1, (int)Math.Round(w)), Math.Max(1, (int)Math.Round(h)), dpi);
    }

    /// <summary>Render the page (1-based) to exactly <paramref name="width"/> × <paramref name="height"/> pixels.</summary>
    public RenderedPage Render(int page, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        lock (Gate)
        {
            var handle = LoadPage(page);
            try
            {
                var stride = width * 4;
                var pixels = new byte[(long)stride * height];
                var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                try
                {
                    var bitmap = FPDFBitmap_CreateEx(
                        width,
                        height,
                        BitmapBgra,
                        pin.AddrOfPinnedObject(),
                        stride
                    );
                    if (bitmap == IntPtr.Zero)
                    {
                        throw new IngestionException(
                            "The page cannot be rendered (out of memory)."
                        );
                    }

                    try
                    {
                        FPDFBitmap_FillRect(bitmap, 0, 0, width, height, 0xFFFFFFFF);
                        FPDF_RenderPageBitmap(
                            bitmap,
                            handle,
                            0,
                            0,
                            width,
                            height,
                            0,
                            RenderAnnotations
                        );
                    }
                    finally
                    {
                        FPDFBitmap_Destroy(bitmap);
                    }
                }
                finally
                {
                    pin.Free();
                }

                return new RenderedPage(width, height, pixels);
            }
            finally
            {
                FPDF_ClosePage(handle);
            }
        }
    }

    private IntPtr LoadPage(int page)
    {
        ObjectDisposedException.ThrowIf(_document == IntPtr.Zero, this);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(page, PageCount);
        var handle = FPDF_LoadPage(_document, page - 1);
        return handle == IntPtr.Zero
            ? throw new IngestionException($"Page {page} of the PDF cannot be rendered.")
            : handle;
    }

    public void Dispose()
    {
        lock (Gate)
        {
            if (_document == IntPtr.Zero)
            {
                return;
            }

            FPDF_CloseDocument(_document);
            _document = IntPtr.Zero;
            Marshal.FreeHGlobal(_data);
        }
    }

    private const int BitmapBgra = 4;
    private const int RenderAnnotations = 0x01;
    private const string Library = "pdfium";

    [LibraryImport(Library)]
    private static partial void FPDF_InitLibrary();

    [LibraryImport(Library)]
    private static partial uint FPDF_GetLastError();

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr FPDF_LoadMemDocument64(IntPtr data, nuint size, string? password);

    [LibraryImport(Library)]
    private static partial void FPDF_CloseDocument(IntPtr document);

    [LibraryImport(Library)]
    private static partial int FPDF_GetPageCount(IntPtr document);

    [LibraryImport(Library)]
    private static partial IntPtr FPDF_LoadPage(IntPtr document, int index);

    [LibraryImport(Library)]
    private static partial void FPDF_ClosePage(IntPtr page);

    [LibraryImport(Library)]
    private static partial float FPDF_GetPageWidthF(IntPtr page);

    [LibraryImport(Library)]
    private static partial float FPDF_GetPageHeightF(IntPtr page);

    [LibraryImport(Library)]
    private static partial IntPtr FPDFBitmap_CreateEx(
        int width,
        int height,
        int format,
        IntPtr buffer,
        int stride
    );

    [LibraryImport(Library)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool FPDFBitmap_FillRect(
        IntPtr bitmap,
        int left,
        int top,
        int width,
        int height,
        uint color
    );

    [LibraryImport(Library)]
    private static partial void FPDFBitmap_Destroy(IntPtr bitmap);

    [LibraryImport(Library)]
    private static partial void FPDF_RenderPageBitmap(
        IntPtr bitmap,
        IntPtr page,
        int startX,
        int startY,
        int sizeX,
        int sizeY,
        int rotate,
        int flags
    );
}

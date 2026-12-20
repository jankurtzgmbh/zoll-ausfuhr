using Windows.Data.Pdf;
using Windows.Storage.Streams;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.PdfView;

namespace ZollAusfuhr.Desktop.PdfView;

/// <summary>
/// Shows PDF pages with the PDF renderer of Windows (<c>Windows.Data.Pdf</c>, part of Windows 10 and 11), as ADR 0008 decides. No PDF library
/// and no native file ships with the application for it. This is the only class that uses the Windows API for PDFs (architecture test).
/// </summary>
internal sealed class WindowsPdfRenderer : IPdfRenderer
{
    // Windows gives page sizes in device-independent pixels (1/96 inch); the reading of the PDF measures in points (1/72 inch).
    private const double PointsPerDip = 72.0 / 96.0;

    /// <inheritdoc/>
    public async Task<IRenderedPdf> OpenAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (new FileInfo(path).Length > PdfLimits.MaxFileBytes)
        {
            throw new PdfTooLargeException("The file is larger than the view shows.");
        }

        // The file is read into memory first: the file stays free for other programs, and a path on a network share needs no file broker.
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(true);
        var stream = new MemoryStream(bytes, writable: false).AsRandomAccessStream();
        try
        {
            var document = await PdfDocument.LoadFromStreamAsync(stream).AsTask(cancellationToken).ConfigureAwait(true);
            if (document.PageCount > PdfLimits.MaxPages)
            {
                throw new PdfTooLargeException("The document has more pages than the view shows.");
            }

            var pages = new List<PageSize>((int)document.PageCount);
            for (uint index = 0; index < document.PageCount; index++)
            {
                // Measuring a page runs on this thread; the cancellation stops it between two pages.
                cancellationToken.ThrowIfCancellationRequested();
                using var page = document.GetPage(index);
                pages.Add(new PageSize(page.Size.Width * PointsPerDip, page.Size.Height * PointsPerDip));
            }

            if (!PdfLimits.AreShowable(pages))
            {
                throw new PdfTooLargeException("A page is larger than the view shows.");
            }

            return new Rendered(document, stream, pages);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private sealed class Rendered(PdfDocument document, IRandomAccessStream stream, IReadOnlyList<PageSize> pages) : IRenderedPdf
    {
        public IReadOnlyList<PageSize> Pages { get; } = pages;

        public async Task<Bitmap> RenderAsync(int pageNumber, int width, int height, CancellationToken cancellationToken)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(pageNumber, Pages.Count);
            using var page = document.GetPage((uint)(pageNumber - 1));
            using var output = new InMemoryRandomAccessStream();
            // Whatever the caller asks, the picture stays within the pixel budget.
            var (fitWidth, fitHeight) = PdfLimits.FitPicture(width, height);
            var options = new PdfPageRenderOptions { DestinationWidth = (uint)fitWidth, DestinationHeight = (uint)fitHeight };
            await page.RenderToStreamAsync(output, options).AsTask(cancellationToken).ConfigureAwait(true);
            output.Seek(0);
            using var picture = output.AsStreamForRead();
            using var decoded = Image.FromStream(picture);
            return new Bitmap(decoded);
        }

        public void Dispose() => stream.Dispose();
    }
}

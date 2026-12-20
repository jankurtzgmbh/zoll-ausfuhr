using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop.PdfView;

/// <summary>Opens a PDF to show its pages as pictures (ADR 0008). The application uses <see cref="WindowsPdfRenderer"/>; tests use their own.</summary>
internal interface IPdfRenderer
{
    /// <summary>Opens a PDF.</summary>
    /// <param name="path">The full path of the file.</param>
    /// <param name="cancellationToken">Cancels the opening.</param>
    /// <exception cref="OperationCanceledException">The opening was cancelled.</exception>
    /// <exception cref="PdfTooLargeException">The file, the page count or a page size is over the limits of <c>PdfLimits</c>.</exception>
    /// <exception cref="Exception">Any other exception: the file cannot be shown (missing, locked, damaged, protected by a password).</exception>
    Task<IRenderedPdf> OpenAsync(string path, CancellationToken cancellationToken);
}

/// <summary>An opened PDF whose pages can be drawn.</summary>
internal interface IRenderedPdf : IDisposable
{
    /// <summary>Gets the size of every page as it is shown, in points.</summary>
    IReadOnlyList<PageSize> Pages { get; }

    /// <summary>Draws a page into a new picture of the given size.</summary>
    /// <param name="pageNumber">The page, starting at 1.</param>
    /// <param name="width">The width of the picture in pixels.</param>
    /// <param name="height">The height of the picture in pixels.</param>
    /// <param name="cancellationToken">Cancels the drawing.</param>
    Task<Bitmap> RenderAsync(int pageNumber, int width, int height, CancellationToken cancellationToken);
}

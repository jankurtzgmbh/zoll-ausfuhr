using ZollAusfuhr.Desktop.PdfView;
using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop.Tests;

/// <summary>Opens every path as a document of A4 pages at once, without Windows.Data.Pdf; a path containing „kaputt“ cannot be opened, one containing „zugross“ is over the limits.</summary>
internal sealed class FakePdfRenderer(int pages = 2) : IPdfRenderer
{
    public List<string> Opened { get; } = [];

    public List<(int Page, int Width, int Height)> Rendered { get; } = [];

    /// <summary>Gets or sets a gate; opening a document waits for it (and for cancellation) when it is set.</summary>
    public TaskCompletionSource? OpenGate { get; set; }

    /// <summary>Gets or sets whether drawing a page waits until the test completes it in <see cref="Pending"/>.</summary>
    public bool HoldRendering { get; set; }

    /// <summary>Gets the pages whose drawing is held back, in the order they were asked for.</summary>
    public List<PendingRender> Pending { get; } = [];

    /// <summary>One page whose picture the test delivers late.</summary>
    /// <param name="Page">The page.</param>
    /// <param name="Width">The width asked for.</param>
    /// <param name="Result">Completed by the test; cancelled when the viewer gives the page up.</param>
    internal sealed record PendingRender(int Page, int Width, TaskCompletionSource<Bitmap> Result);

    public async Task<IRenderedPdf> OpenAsync(string path, CancellationToken cancellationToken)
    {
        Opened.Add(path);
        if (OpenGate is not null)
        {
            await OpenGate.Task.WaitAsync(cancellationToken);
        }

        if (path.Contains("kaputt", StringComparison.Ordinal))
        {
            throw new InvalidDataException("damaged");
        }

        if (path.Contains("zugross", StringComparison.Ordinal))
        {
            throw new PdfTooLargeException("too large");
        }

        return new Document(this, Enumerable.Repeat(new PageSize(595, 842), pages).ToList());
    }

    private sealed class Document(FakePdfRenderer owner, IReadOnlyList<PageSize> pages) : IRenderedPdf
    {
        public IReadOnlyList<PageSize> Pages { get; } = pages;

        public Task<Bitmap> RenderAsync(int pageNumber, int width, int height, CancellationToken cancellationToken)
        {
            owner.Rendered.Add((pageNumber, width, height));
            if (!owner.HoldRendering)
            {
                return Task.FromResult(new Bitmap(width, height));
            }

            var result = new TaskCompletionSource<Bitmap>();
            cancellationToken.Register(() => result.TrySetCanceled(cancellationToken));
            owner.Pending.Add(new PendingRender(pageNumber, width, result));
            return result.Task;
        }

        public void Dispose()
        {
        }
    }
}

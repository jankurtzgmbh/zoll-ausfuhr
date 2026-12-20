using ZollAusfuhr.Desktop.PdfView;
using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop.Tests;

/// <summary>Opens every path as a document of A4 pages at once, without Windows.Data.Pdf; a path containing „kaputt“ cannot be opened.</summary>
internal sealed class FakePdfRenderer(int pages = 2) : IPdfRenderer
{
    public List<string> Opened { get; } = [];

    public List<(int Page, int Width, int Height)> Rendered { get; } = [];

    public Task<IRenderedPdf> OpenAsync(string path, CancellationToken cancellationToken)
    {
        Opened.Add(path);
        if (path.Contains("kaputt", StringComparison.Ordinal))
        {
            return Task.FromException<IRenderedPdf>(new InvalidDataException("damaged"));
        }

        return Task.FromResult<IRenderedPdf>(new Document(this, Enumerable.Repeat(new PageSize(595, 842), pages).ToList()));
    }

    private sealed class Document(FakePdfRenderer owner, IReadOnlyList<PageSize> pages) : IRenderedPdf
    {
        public IReadOnlyList<PageSize> Pages { get; } = pages;

        public Task<Bitmap> RenderAsync(int pageNumber, int width, int height, CancellationToken cancellationToken)
        {
            owner.Rendered.Add((pageNumber, width, height));
            return Task.FromResult(new Bitmap(width, height));
        }

        public void Dispose()
        {
        }
    }
}

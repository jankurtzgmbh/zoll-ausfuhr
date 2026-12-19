using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Measures text the way <see cref="PdfTextWriter"/> will write it: in the font of the printed word if the page
/// already shows every character in that font, otherwise in the replacement font Noto Sans.
/// </summary>
public sealed class PdfTextMeasurer : ITextMeasurer, IDisposable
{
    private readonly PdfDocument document;
    private readonly IReadOnlyList<IndirectReference> references;
    private readonly Dictionary<int, PageContent?> pages = [];

    private PdfTextMeasurer(PdfDocument document, IReadOnlyList<IndirectReference> references)
    {
        this.document = document;
        this.references = references;
    }

    /// <summary>Opens a document for measuring.</summary>
    /// <param name="content">The bytes of the PDF file.</param>
    /// <param name="name">The file name for messages.</param>
    /// <returns>The measurer, or an error if the file cannot be read.</returns>
    public static Result<PdfTextMeasurer> Open(byte[] content, string name)
    {
        PdfDocument? document = null;
        try
        {
            document = PdfDocument.Open(content);
            return new PdfTextMeasurer(document, PageObjects.References(document.Structure));
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            document?.Dispose();
            var error = OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.Damaged, name);
            return error with { Detail = $"{exception.GetType().Name}: {exception.Message}" };
        }
    }

    /// <inheritdoc/>
    public double Width(int page, double left, double baseline, string text, double fontSize)
    {
        ArgumentNullException.ThrowIfNull(text);
        var run = Page(page)?.Choose(text, left, baseline) ?? InsertionRun.InReplacementFont(text);
        return run.Width * fontSize;
    }

    /// <inheritdoc/>
    public void Dispose() => document.Dispose();

    private PageContent? Page(int number)
    {
        if (number < 1 || number > references.Count)
        {
            return null;
        }

        if (!pages.TryGetValue(number, out var content))
        {
            try
            {
                content = PageContent.Read(document, references, number);
            }
            catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
            {
                // The writer refuses such a page anyway; the width only has to be plausible.
                content = null;
            }

            pages[number] = content;
        }

        return content;
    }
}

using System.Security.Cryptography;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Annotations;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Exceptions;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Pdf.Text;

/// <summary>Reads the text of PDF documents with PdfPig. A bad file ends in an error result, never in an exception.</summary>
public sealed class PdfTextReader(PdfReaderOptions options, TimeProvider timeProvider) : IDocumentTextReader
{
    private const double BytesPerMegabyte = 1024 * 1024;

    public async Task<Result<DocumentText>> ReadAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var name = Path.GetFileName(path);

        var content = await ReadFileAsync(path, name, cancellationToken).ConfigureAwait(false);
        if (!content.IsSuccess)
        {
            return content.Error!;
        }

        // PdfPig cannot be cancelled. On timeout the caller gets an error at once; the abandoned parser thread
        // ends on its own and holds no file handle, because it works on the bytes in memory.
        var parsing = Task.Run(() => Read(content.Value, name, cancellationToken), cancellationToken);
        try
        {
            return await parsing.WaitAsync(options.Timeout, timeProvider, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return OperationError.Create(
                ErrorKind.Invalid, DocumentMessageKeys.Timeout, name, (long)options.Timeout.TotalSeconds);
        }
    }

    internal async Task<Result<byte[]>> ReadFileAsync(string path, string name, CancellationToken cancellationToken)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists)
            {
                return OperationError.Create(ErrorKind.NotFound, DocumentMessageKeys.NotFound, name);
            }

            if (file.Length > options.MaxFileBytes)
            {
                return TooLarge(name);
            }

            var content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);

            // The file may have grown between the size check and reading.
            return content.LongLength > options.MaxFileBytes ? TooLarge(name) : content;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            var error = OperationError.Create(ErrorKind.StorageFailure, DocumentMessageKeys.Unreadable, name);
            return error with { Detail = exception.Message };
        }
    }

    /// <summary>Reads the text of a document held in memory (no timeout; the caller has limited its size). A bad file ends in an error result.</summary>
    /// <param name="content">The bytes of the file.</param>
    /// <param name="name">The file name for messages.</param>
    /// <param name="cancellationToken">Cancels between pages.</param>
    /// <param name="refuseEncrypted">
    /// Refuse an encrypted file even if it opens without a password. Reading its text is fine, but a correction would append
    /// unencrypted objects to it.
    /// </param>
    internal Result<DocumentText> Read(byte[] content, string name, CancellationToken cancellationToken, bool refuseEncrypted = false)
    {
        try
        {
            using var document = PdfDocument.Open(content);
            if (refuseEncrypted && document.IsEncrypted)
            {
                return OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.Protected, name);
            }

            if (document.NumberOfPages > options.MaxPages)
            {
                return OperationError.Create(
                    ErrorKind.TooLarge, DocumentMessageKeys.TooManyPages, name, document.NumberOfPages, options.MaxPages);
            }

            var streamError = StreamLimitCheck.Check(document, name, options, cancellationToken);
            if (streamError is not null)
            {
                return streamError;
            }

            var pages = new List<TextPage>(document.NumberOfPages);
            string? letterhead = null;
            foreach (var page in document.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                letterhead = page.Number == 1 ? LetterheadReader.Read(page) : letterhead;
                pages.Add(ReadPage(page));
            }

            return new DocumentText(pages) { Fingerprint = Convert.ToHexString(SHA256.HashData(content)), Letterhead = letterhead };
        }
        catch (PdfDocumentEncryptedException exception)
        {
            var error = OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.Protected, name);
            return error with { Detail = exception.Message };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // PdfPig reports damaged files with many exception types, including index and format errors.
            var error = OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.Damaged, name);
            return error with { Detail = $"{exception.GetType().Name}: {exception.Message}" };
        }
    }

    /// <summary>A note typed into the file with a PDF editor sits beside the printed text; the previous solution looked for it within this distance of a printed line.</summary>
    private const double AnnotationReach = 15;

    private const double AnnotationCharacterWidth = 0.5;

    private const double DefaultAnnotationSize = 10;

    private TextPage ReadPage(Page page)
    {
        var glyphs = page.Letters.Select(letter => new Glyph(
            letter.Value,
            letter.StartBaseLine.X,
            letter.EndBaseLine.X,
            page.Height - letter.StartBaseLine.Y,
            letter.PointSize)).ToList();
        glyphs.AddRange(AnnotationGlyphs(page, glyphs));
        return new TextPage(page.Number, page.Width, page.Height, LineBuilder.Build(glyphs, options.LineTolerance));
    }

    /// <summary>
    /// The text of free-text notes (for example a gross mass typed beside a blank), read as if it were printed. It takes the baseline of the
    /// printed line it overlaps within <see cref="AnnotationReach"/>, so that it reads as part of that line.
    /// </summary>
    private static IEnumerable<Glyph> AnnotationGlyphs(Page page, List<Glyph> printed)
    {
        foreach (var note in page.GetAnnotations().Where(a => a.Type == AnnotationType.FreeText && !string.IsNullOrWhiteSpace(a.Content)))
        {
            var box = note.Rectangle;
            var middle = page.Height - ((box.Bottom + box.Top) / 2);
            var line = printed
                .Where(glyph => glyph.Right > box.Left && glyph.Left < box.Right && Math.Abs(glyph.Top - middle) <= AnnotationReach)
                .OrderBy(glyph => Math.Abs(glyph.Top - middle))
                .Cast<Glyph?>()
                .FirstOrDefault();
            var size = line?.FontSize ?? DefaultAnnotationSize;
            var top = line?.Top ?? (page.Height - box.Bottom - (0.25 * size));
            var left = box.Left;
            foreach (var character in note.Content!.Trim())
            {
                var width = AnnotationCharacterWidth * size;
                yield return new Glyph(character.ToString(), left, left + width, top, size);
                left += width;
            }
        }
    }

    private OperationError TooLarge(string name) => OperationError.Create(
        ErrorKind.TooLarge, DocumentMessageKeys.TooLarge, name, (long)Math.Ceiling(options.MaxFileBytes / BytesPerMegabyte));
}

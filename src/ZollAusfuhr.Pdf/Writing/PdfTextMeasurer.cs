using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.PdfFonts;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Measures text in the font of a printed word of one PDF document. Characters the font does not contain are
/// measured with the average width of its letters and digits; the replacement font (next step) takes their place.
/// </summary>
public sealed class PdfTextMeasurer : ITextMeasurer, IDisposable
{
    private const double SamePlace = 1;
    private const double UnknownFontWidth = 0.5;
    private readonly PdfDocument document;
    private readonly Dictionary<IFont, FontWidths> widths = new(ReferenceEqualityComparer.Instance);

    private PdfTextMeasurer(PdfDocument document)
    {
        this.document = document;
    }

    /// <summary>Opens a document for measuring.</summary>
    /// <param name="content">The bytes of the PDF file.</param>
    /// <param name="name">The file name for messages.</param>
    /// <returns>The measurer, or an error if the file cannot be read.</returns>
    public static Result<PdfTextMeasurer> Open(byte[] content, string name)
    {
        try
        {
            return new PdfTextMeasurer(PdfDocument.Open(content));
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            var error = OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.Damaged, name);
            return error with { Detail = $"{exception.GetType().Name}: {exception.Message}" };
        }
    }

    /// <inheritdoc/>
    public double Width(int page, double left, double baseline, string text, double fontSize)
    {
        ArgumentNullException.ThrowIfNull(text);
        var font = page >= 1 && page <= document.NumberOfPages ? FontAt(document.GetPage(page), left, baseline) : null;
        if (font is null)
        {
            return text.Length * UnknownFontWidth * fontSize;
        }

        if (!widths.TryGetValue(font, out var table))
        {
            table = new FontWidths(font);
            widths[font] = table;
        }

        return text.Sum(table.Width) * fontSize;
    }

    /// <inheritdoc/>
    public void Dispose() => document.Dispose();

    /// <summary>The font of the letter at the place, else of the nearest letter on the same line, else of the first letter of the page.</summary>
    private static IFont? FontAt(Page page, double left, double baseline)
    {
        var onLine = page.Letters
            .Where(letter => Math.Abs(page.Height - letter.StartBaseLine.Y - baseline) <= SamePlace && letter.GetFont() is not null)
            .OrderBy(letter => Math.Abs(letter.StartBaseLine.X - left))
            .FirstOrDefault();
        return (onLine ?? page.Letters.FirstOrDefault(letter => letter.GetFont() is not null))?.GetFont();
    }

    /// <summary>The widths of the characters of one font, per unit of font size.</summary>
    private sealed class FontWidths
    {
        private const int SimpleCodes = 256;
        private const int CompositeCodes = 65536;
        private readonly Dictionary<char, double> known = [];
        private readonly double fallback;

        public FontWidths(IFont font)
        {
            var codes = IsComposite(font) ? CompositeCodes : SimpleCodes;
            for (var code = 0; code < codes; code++)
            {
                if (font.TryGetUnicode(code, out var unicode) && unicode is { Length: 1 } && !known.ContainsKey(unicode[0]))
                {
                    var width = font.GetBoundingBox(code).Width;
                    if (width > 0)
                    {
                        known[unicode[0]] = width;
                    }
                }
            }

            var common = known.Where(pair => char.IsAsciiLetterOrDigit(pair.Key)).Select(pair => pair.Value).ToList();
            fallback = common.Count > 0 ? common.Average() : UnknownFontWidth;
        }

        public double Width(char character) => known.TryGetValue(character, out var width) ? width : fallback;

        /// <summary>A composite font reads two bytes per character code where a simple font reads one.</summary>
        private static bool IsComposite(IFont font)
        {
            using var bytes = new MemoryInputBytes(new byte[] { 0, 65 });
            bytes.MoveNext();
            font.ReadCharacterCode(bytes, out var length);
            return length > 1;
        }
    }
}

using System.IO.Compression;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Tokens;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Removes printed text from a PDF file. The glyphs are taken out of the content stream (not covered), the
/// changed pages are appended as an incremental update, and the result is read again: every other letter must
/// still stand where it stood. If anything does not fit, no file is returned.
/// </summary>
internal static class PdfTextRemover
{
    private const double Tolerance = 0.5;
    private const double SamePlace = 0.01;

    public static Result<byte[]> Remove(byte[] pdf, IReadOnlyList<TextRemoval> removals, string name, PdfReaderOptions options)
    {
        if (removals.Count == 0)
        {
            return pdf;
        }

        try
        {
            using var document = PdfDocument.Open(pdf);
            var limit = StreamLimitCheck.Check(document, name, options, CancellationToken.None);
            if (limit is not null)
            {
                return limit;
            }

            var update = new IncrementalUpdate(pdf, document.Structure);
            var references = PageObjects.References(document.Structure);
            var removed = new Dictionary<int, IReadOnlyCollection<ShownGlyph>>();
            foreach (var group in removals.GroupBy(removal => removal.Page))
            {
                var page = RemoveFromPage(document, references, group.ToList(), update, name);
                if (!page.IsSuccess)
                {
                    return page.Error!;
                }

                removed[group.Key] = page.Value;
            }

            var corrected = update.Write();
            return Verify(document, corrected, removed, name) ?? (Result<byte[]>)corrected;
        }
        catch (PdfDocumentEncryptedException)
        {
            return OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.Protected, name);
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            // PdfPig and the content parser report unusual files with many exception types.
            var error = OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.NotCorrectable, name);
            return error with { Detail = $"{exception.GetType().Name}: {exception.Message}" };
        }
    }

    private static Result<IReadOnlyCollection<ShownGlyph>> RemoveFromPage(
        PdfDocument document, IReadOnlyList<IndirectReference> references, List<TextRemoval> removals, IncrementalUpdate update, string name)
    {
        var number = removals[0].Page;
        if (number < 1 || number > references.Count)
        {
            return NotFound(name, removals[0]);
        }

        var page = document.GetPage(number);
        if (page.Rotation.Value != 0)
        {
            var error = OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.NotCorrectable, name);
            return error with { Detail = $"Page {number} is rotated." };
        }

        var structure = document.Structure;
        var dictionary = PageObjects.Dictionary(structure, references[number - 1]);
        var content = Content(structure, dictionary);
        var operations = ContentStreamParser.Parse(content);
        var initial = TransformationMatrix.GetTranslationMatrix(-page.CropBox.Bounds.Left, -page.CropBox.Bounds.Bottom);
        var fonts = PageFonts.Lookup(structure, page, PageObjects.Resources(structure, dictionary));
        var glyphs = TextLayout.Glyphs(operations, fonts, initial, page.Height);

        var removed = new HashSet<ShownGlyph>();
        foreach (var removal in removals)
        {
            var found = GlyphMatcher.Find(glyphs, removal, Tolerance);
            if (found.Count == 0)
            {
                return NotFound(name, removal);
            }

            removed.UnionWith(found);
        }

        var edited = ContentStreamEditor.Remove(content, operations, removed);
        var stream = update.Add(Compressed(edited));
        update.Replace(references[number - 1], dictionary.With(NameToken.Contents, new IndirectReferenceToken(stream)));
        return removed;
    }

    private static byte[] Content(Structure structure, DictionaryToken page)
    {
        page.TryGet(NameToken.Contents, out var token);
        var parts = PageObjects.Resolve<ArrayToken>(structure, token)?.Data ?? (token is null ? [] : [token]);
        var content = new MemoryStream();
        foreach (var part in parts)
        {
            var stream = PageObjects.Resolve<StreamToken>(structure, part) ?? throw new FormatException("A page content is not a stream.");
            content.Write(stream.Decode(structure.FilterProvider, structure.TokenScanner).Span);

            // The content streams of a page form one stream; a line break keeps the tokens of two parts apart.
            content.WriteByte((byte)'\n');
        }

        return content.ToArray();
    }

    private static StreamToken Compressed(byte[] content)
    {
        var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, true))
        {
            zlib.Write(content);
        }

        var dictionary = new DictionaryToken(new Dictionary<NameToken, IToken>
        {
            [NameToken.Filter] = NameToken.FlateDecode,
            [NameToken.Length] = new NumericToken(packed.Length),
        });
        return new StreamToken(dictionary, packed.ToArray());
    }

    private static OperationError? Verify(
        PdfDocument original, byte[] corrected, Dictionary<int, IReadOnlyCollection<ShownGlyph>> removed, string name)
    {
        using var result = PdfDocument.Open(corrected);
        if (result.NumberOfPages != original.NumberOfPages)
        {
            return CheckFailed(name, 0);
        }

        foreach (var (number, glyphs) in removed)
        {
            var before = original.GetPage(number);
            var expected = before.Letters.Where(letter => !glyphs.Any(glyph => IsLetterOf(glyph, letter, before.Height))).ToList();
            var actual = result.GetPage(number).Letters;
            if (expected.Count != actual.Count || expected.Zip(actual).Any(pair => !SameLetter(pair.First, pair.Second)))
            {
                return CheckFailed(name, number);
            }
        }

        return null;
    }

    private static bool IsLetterOf(ShownGlyph glyph, Letter letter, double pageHeight) =>
        Math.Abs(glyph.Left - letter.StartBaseLine.X) < SamePlace && Math.Abs(glyph.Baseline - (pageHeight - letter.StartBaseLine.Y)) < SamePlace;

    private static bool SameLetter(Letter expected, Letter actual) =>
        string.Equals(expected.Value, actual.Value, StringComparison.Ordinal)
        && Math.Abs(expected.StartBaseLine.X - actual.StartBaseLine.X) < SamePlace
        && Math.Abs(expected.StartBaseLine.Y - actual.StartBaseLine.Y) < SamePlace;

    private static OperationError NotFound(string name, TextRemoval removal) =>
        OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.TextNotFound, name, removal.Page, removal.Text);

    private static OperationError CheckFailed(string name, int page) =>
        OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.CorrectionCheckFailed, name, page);
}

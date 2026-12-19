using System.Globalization;
using System.IO.Compression;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Exceptions;
using UglyToad.PdfPig.Tokens;
using UglyToad.PdfPig.Writer;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Removes printed text from a PDF file and writes new text. The glyphs are taken out of the content stream (not
/// covered), new text is appended to the content of its page, the changed pages are appended as an incremental
/// update, and the result is read again: every other letter must still stand where it stood and every new letter
/// where it was meant to. If anything does not fit, no file is returned.
/// </summary>
internal static class PdfTextWriter
{
    private const double Tolerance = 0.5;
    private const double SamePlace = 0.01;

    public static Result<byte[]> Write(
        byte[] pdf, IReadOnlyList<TextRemoval> removals, IReadOnlyList<TextInsertion> insertions, string name, PdfReaderOptions options,
        IFontSource? fonts = null, List<string>? usedFonts = null)
    {
        fonts ??= InstalledFont.None;
        if (removals.Count == 0 && insertions.Count == 0)
        {
            return pdf;
        }

        try
        {
            using var document = PdfDocument.Open(pdf);

            // An encrypted file may open without a password, but the objects of the update would not be encrypted.
            if (document.IsEncrypted)
            {
                return OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.Protected, name);
            }

            var limit = StreamLimitCheck.Check(document, name, options, CancellationToken.None);
            if (limit is not null)
            {
                return limit;
            }

            var update = new IncrementalUpdate(pdf, document.Structure);
            var references = PageObjects.References(document.Structure);
            var pages = new Dictionary<int, PagePlan>();
            foreach (var number in removals.Select(removal => removal.Page).Concat(insertions.Select(insertion => insertion.Page)).Distinct().Order())
            {
                if (number < 1 || number > references.Count)
                {
                    return removals.FirstOrDefault(removal => removal.Page == number) is { } removal
                        ? NotFound(name, removal)
                        : NotWritable(name, insertions.First(insertion => insertion.Page == number), "The page does not exist.");
                }

                var page = PlanPage(
                    PageContent.Read(document, references, number),
                    [.. removals.Where(removal => removal.Page == number)],
                    [.. insertions.Where(insertion => insertion.Page == number)],
                    name,
                    fonts);
                if (!page.IsSuccess)
                {
                    return page.Error!;
                }

                pages[number] = page.Value;
            }

            var embedded = Embed(pages.Values, update);
            foreach (var page in pages.Values)
            {
                WritePage(page, embedded, update);
            }

            var corrected = update.Write();
            var failed = Verify(document, corrected, pages.Values, name);
            if (failed is not null)
            {
                return failed;
            }

            usedFonts?.AddRange(pages.Values.SelectMany(page => page.Runs).Select(entry => entry.Run.Description).Distinct(StringComparer.Ordinal));
            return corrected;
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

    private static ShownGlyph? HiddenAtRemoval(IReadOnlyList<ShownGlyph> glyphs, List<TextRemoval> removals)
    {
        foreach (var removal in removals)
        {
            var there = glyphs.Where(glyph => !string.IsNullOrWhiteSpace(glyph.Text) && IsNear(glyph, removal)).ToList();
            var hidden = there.Where(glyph => glyph.Hidden is not null).ToList();
            if (hidden.Count > 0 && hidden.Count * 2 >= there.Count)
            {
                return hidden[0];
            }
        }

        return null;
    }

    // The same place test as GlyphMatcher: a glyph there could be taken for, or hide behind, the text to be removed.
    private static bool IsNear(ShownGlyph glyph, TextRemoval removal) =>
        glyph.Center >= removal.Left - Tolerance && glyph.Center <= removal.Right + Tolerance
        && Math.Abs(glyph.Baseline - removal.Baseline) <= Tolerance;

    private static Result<PagePlan> PlanPage(PageContent page, List<TextRemoval> removals, List<TextInsertion> insertions, string name, IFontSource fonts)
    {
        // Text that is read but not seen (an OCR layer under a scan, text outside its clip, transparent text): what the reader
        // read is then not what the page shows, and removing it would leave the printed text standing.
        // Only text in the place of a removal matters: a hidden glyph elsewhere (a space or a comma that a text box clips at its line end)
        // changes neither what is removed nor what the page shows there. White space paints nothing. At a place where at least half of the
        // letters are not painted, what was read is not what is shown (an OCR layer under a scan), and the removal would not remove what is seen.
        if (HiddenAtRemoval(page.Glyphs, removals) is { } hidden)
        {
            var error = OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.HiddenText, name, page.Number);
            return error with { Detail = $"\"{hidden.Text}\" at {Number(hidden.Left)}/{Number(hidden.Baseline)}: {hidden.Hidden}." };
        }

        // The token writer does not escape '#' itself, so such a name would not read back as written; the page dictionary is always rewritten.
        if ((page.FontResources?.Data.Keys ?? []).FirstOrDefault(key => key.Contains('#', StringComparison.Ordinal)) is { } unwritable)
        {
            var error = OperationError.Create(ErrorKind.Unsupported, DocumentMessageKeys.NotCorrectable, name);
            return error with { Detail = $"The font resource name \"{unwritable}\" on page {page.Number} cannot be written back unchanged." };
        }

        var removed = new HashSet<ShownGlyph>();
        foreach (var removal in removals)
        {
            var found = GlyphMatcher.Find(page.Glyphs, removal, Tolerance);
            if (found.Count == 0)
            {
                return NotFound(name, removal);
            }

            removed.UnionWith(found);
        }

        var runs = new List<(TextInsertion Insertion, InsertionRun Run)>();
        foreach (var insertion in insertions)
        {
            var run = page.Choose(insertion.Text, insertion.StyleLeft, insertion.StyleBaseline, fonts);
            if (run.Substitute is { } substitute && run.Glyphs.FirstOrDefault(glyph => !substitute.Has(glyph.Character)) is { } missing)
            {
                return NotWritable(name, insertion, $"The replacement font has no glyph for U+{(int)missing.Character:X4}.");
            }

            runs.Add((insertion, run));
        }

        return new PagePlan(page, removed, runs);
    }

    // One embedded font per replacement font used, shared by all pages; it holds the characters of all texts set in it.
    private static Dictionary<ReplacementFont, ReplacementFont.Embedded> Embed(IEnumerable<PagePlan> pages, IncrementalUpdate update)
    {
        var characters = new Dictionary<ReplacementFont, HashSet<char>>();
        foreach (var run in pages.SelectMany(page => page.Runs).Select(entry => entry.Run).Where(run => run.Substitute is not null))
        {
            if (!characters.TryGetValue(run.Substitute!, out var set))
            {
                characters[run.Substitute!] = set = [];
            }

            set.UnionWith(run.Glyphs.Select(glyph => glyph.Character));
        }

        // In the order of first use, so that the same input always gives the same file.
        return characters.ToDictionary(pair => pair.Key, pair => pair.Key.Embed(pair.Value, update));
    }

    private static void WritePage(PagePlan plan, Dictionary<ReplacementFont, ReplacementFont.Embedded> embedded, IncrementalUpdate update)
    {
        var page = plan.Page;
        var content = plan.Removed.Count == 0 ? page.Content : ContentStreamEditor.Remove(page.Content, page.Operations, plan.Removed);
        var dictionary = page.Dictionary;
        if (plan.Runs.Count > 0)
        {
            // Every replacement font of this page gets a resource name the page does not use yet.
            var names = new Dictionary<ReplacementFont, string>();
            foreach (var font in plan.Runs.Select(entry => entry.Run.Substitute).OfType<ReplacementFont>().Distinct())
            {
                names[font] = FreeFontName(page.FontResources, names.Values);
            }

            content = Append(content, page, plan.Runs, names, embedded);
            if (names.Count > 0)
            {
                dictionary = dictionary.With(NameToken.Resources, WithFonts(page, names.ToDictionary(pair => pair.Value, pair => embedded[pair.Key].Font)));
            }
        }

        var stream = update.Add(Compressed(content));
        update.Replace(page.Reference, dictionary.With(NameToken.Contents, new IndirectReferenceToken(stream)));
    }

    /// <summary>
    /// Puts the content between <c>q</c> and <c>Q</c> so that the new text starts in the initial graphics state,
    /// whatever the content leaves behind, and writes the new text behind it.
    /// </summary>
    private static byte[] Append(
        byte[] content, PageContent page, List<(TextInsertion Insertion, InsertionRun Run)> runs,
        Dictionary<ReplacementFont, string> names, Dictionary<ReplacementFont, ReplacementFont.Embedded> embedded)
    {
        // A content stream may restore more states than it saves, or leave some open; enough q in front and Q behind close every one.
        var depth = 0;
        var lowest = 0;
        foreach (var operation in page.Operations)
        {
            depth += operation.Operator switch { "q" => 1, "Q" => -1, _ => 0 };
            lowest = Math.Min(lowest, depth);
        }

        var saves = 1 - lowest;
        var text = new StringBuilder("\n");
        for (var i = 0; i < saves + depth; i++)
        {
            text.Append("Q\n");
        }

        foreach (var (insertion, run) in runs)
        {
            var font = run.Font ?? names[run.Substitute!];
            var x = insertion.Left + page.Origin.X;
            var y = page.Page.Height - insertion.Baseline + page.Origin.Y;
            text.Append(CultureInfo.InvariantCulture, $"q BT 0 g 0 Tr 0 Tc 0 Tw 100 Tz 0 Ts {Name(font)} {Number(insertion.FontSize)} Tf 1 0 0 1 {Number(x)} {Number(y)} Tm [");
            foreach (var glyph in run.Glyphs)
            {
                var code = run.Font is null ? ReplacementFont.Bytes(embedded[run.Substitute!].Codes[glyph.Character]) : glyph.Code;
                text.Append(code is null ? $" {Number(-glyph.Width * 1000)} " : $"<{Convert.ToHexString(code)}>");
            }

            text.Append("] TJ ET Q\n");
        }

        var output = new MemoryStream(content.Length + text.Length + saves * 2);
        for (var i = 0; i < saves; i++)
        {
            output.Write("q\n"u8);
        }

        output.Write(content);
        output.Write(Encoding.ASCII.GetBytes(text.ToString()));
        return output.ToArray();
    }

    /// <summary>
    /// A resource name as PDF writes it (ISO 32000-1, 7.3.5): written by the same token writer as the resource dictionary, which
    /// escapes white space, delimiters and other bytes as <c>#xx</c>, so the content names exactly the key of the dictionary.
    /// </summary>
    internal static string Name(string name)
    {
        using var output = new MemoryStream();
        TokenWriter.Instance.WriteToken(NameToken.Create(name), output);
        return Encoding.Latin1.GetString(output.ToArray()).TrimEnd();
    }

    private static string Number(double value) => Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>A resource name for a replacement font that neither the page nor an earlier font of the page uses yet.</summary>
    private static string FreeFontName(DictionaryToken? fonts, IEnumerable<string> taken)
    {
        var used = (fonts?.Data.Keys ?? []).Concat(taken).ToHashSet(StringComparer.Ordinal);
        var number = 0;
        while (used.Contains($"ZaFont{number}"))
        {
            number++;
        }

        return $"ZaFont{number}";
    }

    /// <summary>
    /// The resources of the page with the replacement fonts added. The original resources and font dictionary are copied
    /// (a font dictionary stored as its own object is copied into the page), not changed, so other pages keep theirs.
    /// </summary>
    private static DictionaryToken WithFonts(PageContent page, Dictionary<string, IndirectReferenceToken> added)
    {
        var entries = page.Resources?.Data.ToDictionary(pair => NameToken.Create(pair.Key), pair => pair.Value) ?? [];
        var fonts = page.FontResources?.Data.ToDictionary(pair => NameToken.Create(pair.Key), pair => pair.Value) ?? [];
        foreach (var (name, font) in added)
        {
            fonts[NameToken.Create(name)] = font;
        }

        entries[NameToken.Font] = new DictionaryToken(fonts);
        return new DictionaryToken(entries);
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

    private static OperationError? Verify(PdfDocument original, byte[] corrected, IEnumerable<PagePlan> pages, string name)
    {
        using var result = PdfDocument.Open(corrected);
        if (result.NumberOfPages != original.NumberOfPages)
        {
            return CheckFailed(name, 0);
        }

        foreach (var plan in pages)
        {
            var before = original.GetPage(plan.Page.Number);
            var expected = before.Letters.Where(letter => !plan.Removed.Any(glyph => IsLetterOf(glyph, letter, before.Height))).ToList();
            var actual = result.GetPage(plan.Page.Number).Letters;
            if (actual.Count < expected.Count
                || expected.Zip(actual).Any(pair => !SameLetter(pair.First, pair.Second))
                || !AreInserted(actual.Skip(expected.Count).ToList(), plan.Runs, before.Height))
            {
                return CheckFailed(name, plan.Page.Number);
            }
        }

        return null;
    }

    /// <summary>The letters behind the kept ones must be the new texts, glyph by glyph where they were meant to stand. White space is not compared.</summary>
    private static bool AreInserted(List<Letter> letters, List<(TextInsertion Insertion, InsertionRun Run)> runs, double pageHeight)
    {
        var wanted = new List<(string Text, double Left, double Baseline)>();
        foreach (var (insertion, run) in runs)
        {
            var left = insertion.Left;
            foreach (var glyph in run.Glyphs)
            {
                if (!char.IsWhiteSpace(glyph.Character))
                {
                    wanted.Add((glyph.Character.ToString(), left, insertion.Baseline));
                }

                left += glyph.Width * insertion.FontSize;
            }
        }

        var shown = letters.Where(letter => !string.IsNullOrWhiteSpace(letter.Value)).ToList();
        return shown.Count == wanted.Count && shown.Zip(wanted).All(pair =>
            string.Equals(pair.First.Value, pair.Second.Text, StringComparison.Ordinal)
            && Math.Abs(pair.First.StartBaseLine.X - pair.Second.Left) < SamePlace
            && Math.Abs(pageHeight - pair.First.StartBaseLine.Y - pair.Second.Baseline) < SamePlace);
    }

    private static bool IsLetterOf(ShownGlyph glyph, Letter letter, double pageHeight) =>
        Math.Abs(glyph.Left - letter.StartBaseLine.X) < SamePlace && Math.Abs(glyph.Baseline - (pageHeight - letter.StartBaseLine.Y)) < SamePlace;

    private static bool SameLetter(Letter expected, Letter actual) =>
        string.Equals(expected.Value, actual.Value, StringComparison.Ordinal)
        && Math.Abs(expected.StartBaseLine.X - actual.StartBaseLine.X) < SamePlace
        && Math.Abs(expected.StartBaseLine.Y - actual.StartBaseLine.Y) < SamePlace;

    private static OperationError NotFound(string name, TextRemoval removal) =>
        OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.TextNotFound, name, removal.Page, removal.Text);

    private static OperationError NotWritable(string name, TextInsertion insertion, string detail) =>
        OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.TextNotWritable, name, insertion.Page, insertion.Text) with { Detail = detail };

    private static OperationError CheckFailed(string name, int page) =>
        OperationError.Create(ErrorKind.Invalid, DocumentMessageKeys.CorrectionCheckFailed, name, page);

    private sealed record PagePlan(PageContent Page, HashSet<ShownGlyph> Removed, List<(TextInsertion Insertion, InsertionRun Run)> Runs);
}

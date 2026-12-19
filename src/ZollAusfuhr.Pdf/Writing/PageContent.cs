using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>One page as it is stored: its dictionary, its decoded content, the operations and the glyphs they show.</summary>
internal sealed class PageContent
{
    private const double SameLine = 1;

    private PageContent(
        int number,
        Page page,
        IndirectReference reference,
        DictionaryToken dictionary,
        DictionaryToken? resources,
        DictionaryToken? fonts,
        byte[] content,
        IReadOnlyList<ContentOperation> operations,
        IReadOnlyList<ShownGlyph> glyphs)
    {
        Number = number;
        Page = page;
        Reference = reference;
        Dictionary = dictionary;
        Resources = resources;
        FontResources = fonts;
        Content = content;
        Operations = operations;
        Glyphs = glyphs;
    }

    public int Number { get; }

    public Page Page { get; }

    public IndirectReference Reference { get; }

    public DictionaryToken Dictionary { get; }

    public DictionaryToken? Resources { get; }

    /// <summary>The font dictionary of the resources, resolved if it is stored as its own object.</summary>
    public DictionaryToken? FontResources { get; }

    public byte[] Content { get; }

    public IReadOnlyList<ContentOperation> Operations { get; }

    public IReadOnlyList<ShownGlyph> Glyphs { get; }

    /// <summary>The lower left corner of the crop box: the origin of the coordinates of the text reader.</summary>
    public PdfPoint Origin => new(Page.CropBox.Bounds.Left, Page.CropBox.Bounds.Bottom);

    /// <summary>Reads a page. Rotated pages are refused, because their text runs in another direction than the reader measures.</summary>
    public static PageContent Read(PdfDocument document, IReadOnlyList<IndirectReference> references, int number)
    {
        var page = document.GetPage(number);
        if (page.Rotation.Value != 0)
        {
            throw new NotSupportedException($"Page {number} is rotated.");
        }

        var structure = document.Structure;
        var reference = references[number - 1];
        var dictionary = PageObjects.Dictionary(structure, reference);
        var resources = PageObjects.Resources(structure, dictionary);
        var fontResources = resources is not null && resources.TryGet(NameToken.Font, out var fontToken)
            ? PageObjects.Resolve<DictionaryToken>(structure, fontToken)
            : null;
        var content = Decode(structure, dictionary);
        var operations = ContentStreamParser.Parse(content);
        var initial = TransformationMatrix.GetTranslationMatrix(-page.CropBox.Bounds.Left, -page.CropBox.Bounds.Bottom);
        var fonts = PageFonts.Lookup(structure, page, resources);
        var glyphs = TextLayout.Glyphs(operations, fonts, initial, page.Height);
        return new PageContent(number, page, reference, dictionary, resources, fontResources, content, operations, glyphs);
    }

    /// <summary>
    /// The font of the printed glyph at a place: the nearest glyph on the same line, else the first glyph of the
    /// page. Null if the page shows no glyph in a known font.
    /// </summary>
    public string? FontAt(double left, double baseline)
    {
        var onLine = Glyphs
            .Where(glyph => Math.Abs(glyph.Baseline - baseline) <= SameLine)
            .MinBy(glyph => Math.Abs(glyph.Left - left));
        return (onLine ?? (Glyphs.Count > 0 ? Glyphs[0] : null))?.Font;
    }

    /// <summary>
    /// Chooses the font for a new text in the style of the glyph at a place. The font of the page is used if it
    /// already shows every character of the text on this page (so its glyph is surely embedded); white space it does
    /// not show becomes a gap. Otherwise the whole text is set in the replacement font.
    /// </summary>
    public InsertionRun Choose(string text, double styleLeft, double styleBaseline)
    {
        var font = FontAt(styleLeft, styleBaseline);
        if (font is not null && Shown(font) is { } shown && text.All(character => shown.ContainsKey(character) || character == ' '))
        {
            var space = shown.TryGetValue(' ', out var spaceGlyph) ? spaceGlyph.Width : ReplacementFont.Instance.Width(' ');
            return new InsertionRun(font, [.. text.Select(character => shown.TryGetValue(character, out var glyph)
                ? new InsertionGlyph(character, glyph.Width, Bytes(glyph))
                : new InsertionGlyph(character, space, null))]);
        }

        return InsertionRun.InReplacementFont(text);
    }

    private Dictionary<char, ShownGlyph>? Shown(string font)
    {
        var shown = new Dictionary<char, ShownGlyph>();
        foreach (var glyph in Glyphs.Where(glyph => glyph.Font == font && glyph.Text.Length == 1 && glyph.Width > 0))
        {
            shown.TryAdd(glyph.Text[0], glyph);
        }

        return shown.Count > 0 ? shown : null;
    }

    private static byte[] Bytes(ShownGlyph glyph)
    {
        var bytes = new byte[glyph.ByteLength];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(glyph.Code >> (8 * (bytes.Length - 1 - i)));
        }

        return bytes;
    }

    private static byte[] Decode(Structure structure, DictionaryToken page)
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
}

/// <summary>A new text in one font.</summary>
/// <param name="Font">The resource name of a font of the page, or null for the replacement font.</param>
/// <param name="Glyphs">The characters with their widths.</param>
internal sealed record InsertionRun(string? Font, IReadOnlyList<InsertionGlyph> Glyphs)
{
    /// <summary>The text in the replacement font.</summary>
    public static InsertionRun InReplacementFont(string text) =>
        new(null, [.. text.Select(character => new InsertionGlyph(character, ReplacementFont.Instance.Width(character), null))]);

    /// <summary>The width per unit of font size.</summary>
    public double Width => Glyphs.Sum(glyph => glyph.Width);
}

/// <summary>A character of a new text.</summary>
/// <param name="Character">The character.</param>
/// <param name="Width">Its width per unit of font size.</param>
/// <param name="Code">The bytes of its code in the font of the page; null for a gap or for the replacement font.</param>
internal sealed record InsertionGlyph(char Character, double Width, byte[]? Code);

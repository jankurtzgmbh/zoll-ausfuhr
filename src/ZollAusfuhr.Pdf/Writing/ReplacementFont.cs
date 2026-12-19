using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.TrueType;
using UglyToad.PdfPig.Fonts.TrueType.Parser;
using UglyToad.PdfPig.Fonts.TrueType.Subsetting;
using UglyToad.PdfPig.Tokens;
using ZollAusfuhr.Application.Ports;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// A TrueType font that is embedded for inserted text that the font of the invoice cannot show: Noto Sans Regular
/// (SIL Open Font License 1.1, licence text in <c>Fonts/OFL.txt</c>, always available) or a font installed on the
/// computer that has the name of the font of the invoice and may be embedded. It is embedded as a subset of the
/// characters used, as a composite font with the encoding Identity-H (ISO 32000-1, 9.7): the character code is the
/// glyph number of the subset.
/// </summary>
internal sealed class ReplacementFont
{
    /// <summary>The base font name of Noto Sans without the subset tag.</summary>
    public const string FontName = "NotoSans-Regular";

    private const string ResourceName = "ZollAusfuhr.Pdf.NotoSans-Regular.ttf";

    // A subset holds one glyph per character code of a simple font, so at most 255 characters besides .notdef.
    private const int MaxCharacters = 255;

    private static readonly char[] TrialCharacters = ['A', 'a', '0'];

    private static readonly Lazy<ReplacementFont> Loaded = new(Load);

    // One parsed font per installed font, so that planning and writing do not read a font file again for every text.
    private static readonly ConditionalWeakTable<InstalledFont, ReplacementFont?> Installed = [];

    private readonly byte[] program;
    private readonly TrueTypeFont font;
    private readonly double scale;

    private ReplacementFont(byte[] program, TrueTypeFont font, string name, FontOrigin origin)
    {
        this.program = program;
        this.font = font;
        scale = 1.0 / font.GetUnitsPerEm();
        Name = name;
        Origin = origin;
    }

    /// <summary>The font Noto Sans, read once from the assembly.</summary>
    public static ReplacementFont Instance => Loaded.Value;

    /// <summary>Gets the base font name without the subset tag.</summary>
    public string Name { get; }

    /// <summary>Gets where the font comes from.</summary>
    public FontOrigin Origin { get; }

    /// <summary>
    /// Opens an installed font for embedding.
    /// </summary>
    /// <param name="installed">The font file found by the font source.</param>
    /// <returns>The font, or null if the file is no TrueType font with outlines, may not be embedded (OS/2 <c>fsType</c>: restricted
    /// licence, bitmap only, no subsetting) or cannot be subset.</returns>
    public static ReplacementFont? From(InstalledFont installed)
    {
        ArgumentNullException.ThrowIfNull(installed);
        return Installed.GetValue(installed, Open);
    }

    /// <summary>Whether the font has a glyph for the character.</summary>
    public bool Has(char character) =>
        !char.IsSurrogate(character) && font.WindowsUnicodeCMap?.CharacterCodeToGlyphIndex(character) is > 0;

    /// <summary>The advance width of a character per unit of font size; 0 if the font does not have it.</summary>
    public double Width(char character) => Has(character) && font.TryGetAdvanceWidth(character, out var width) ? width * scale : 0;

    /// <summary>
    /// Builds the font objects for the characters used and returns the font dictionary with the code of every
    /// character. The objects are added to the update.
    /// </summary>
    public Embedded Embed(IReadOnlyCollection<char> characters, IncrementalUpdate update)
    {
        var used = characters.Distinct().Order().ToList();
        if (used.Count is 0 or > MaxCharacters || used.Any(character => !Has(character)))
        {
            throw new ArgumentException("The replacement font cannot show these characters.", nameof(characters));
        }

        // The subsetter keeps .notdef as glyph 0 and puts the characters behind it in the given order.
        var subset = TrueTypeSubsetter.Subset(program, new TrueTypeSubsetEncoding(used));
        var codes = used.Select((character, i) => (character, code: i + 1)).ToDictionary(pair => pair.character, pair => pair.code);
        Check(subset, used);

        var tag = Tag(used);
        var baseFont = NameToken.Create($"{tag}+{Name}");
        var file = update.Add(Stream(subset, new Dictionary<NameToken, IToken> { [NameToken.Length1] = new NumericToken(subset.Length) }));
        var descriptor = update.Add(Descriptor(baseFont, file));
        var widths = new ArrayToken([
            new NumericToken(1),
            new ArrayToken(used.Select(character => (IToken)new NumericToken(Math.Round(Width(character) * 1000, 3))).ToArray()),
        ]);
        var descendant = update.Add(new DictionaryToken(new Dictionary<NameToken, IToken>
        {
            [NameToken.Type] = NameToken.Font,
            [NameToken.Subtype] = NameToken.CidFontType2,
            [NameToken.BaseFont] = baseFont,
            [NameToken.CidSystemInfo] = new DictionaryToken(new Dictionary<NameToken, IToken>
            {
                [NameToken.Registry] = new StringToken("Adobe"),
                [NameToken.Ordering] = new StringToken("Identity"),
                [NameToken.Supplement] = new NumericToken(0),
            }),
            [NameToken.FontDescriptor] = new IndirectReferenceToken(descriptor),
            [NameToken.W] = widths,
            [NameToken.CidToGidMap] = NameToken.Identity,
        }));
        var toUnicode = update.Add(Stream(Encoding.ASCII.GetBytes(UnicodeMap(codes)), []));
        var type0 = update.Add(new DictionaryToken(new Dictionary<NameToken, IToken>
        {
            [NameToken.Type] = NameToken.Font,
            [NameToken.Subtype] = NameToken.Type0,
            [NameToken.BaseFont] = baseFont,
            [NameToken.Encoding] = NameToken.IdentityH,
            [NameToken.DescendantFonts] = new ArrayToken([new IndirectReferenceToken(descendant)]),
            [NameToken.ToUnicode] = new IndirectReferenceToken(toUnicode),
        }));
        return new Embedded(new IndirectReferenceToken(type0), codes);
    }

    /// <summary>Writes the code of a character as it stands in a string of the content stream.</summary>
    public static byte[] Bytes(int code) => [(byte)(code >> 8), (byte)code];

    private static ReplacementFont Load()
    {
        using var stream = typeof(ReplacementFont).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded font '{ResourceName}' is missing.");
        var program = new byte[stream.Length];
        stream.ReadExactly(program);
        return new ReplacementFont(program, TrueTypeFontParser.Parse(new TrueTypeDataBytes(new MemoryInputBytes(program))), FontName, FontOrigin.Bundled);
    }

    private static ReplacementFont? Open(InstalledFont installed)
    {
        try
        {
            if (!TrueTypeFile.MayBeEmbedded(installed.Program))
            {
                return null;
            }

            var font = new ReplacementFont(
                installed.Program,
                TrueTypeFontParser.Parse(new TrueTypeDataBytes(new MemoryInputBytes(installed.Program))),
                TrueTypeFile.SafeName(installed.Name),
                FontOrigin.Installed);

            // Try the font once, so that a file PdfPig cannot subset is not chosen and then fails the whole correction.
            var sample = TrialCharacters.Where(font.Has).ToList();
            if (sample.Count == 0)
            {
                return null;
            }

            var subset = TrueTypeSubsetter.Subset(font.program, new TrueTypeSubsetEncoding(sample));
            font.Check(subset, sample);
            return font;
        }
        catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
        {
            // Installed fonts are arbitrary files; whatever is wrong with one, the text is set in Noto Sans instead.
            return null;
        }
    }

    /// <summary>Makes sure the subset holds the glyphs in the expected order, by comparing their widths with the full font.</summary>
    private void Check(byte[] subset, List<char> used)
    {
        var parsed = TrueTypeFontParser.Parse(new TrueTypeDataBytes(new MemoryInputBytes(subset)));
        var metrics = parsed.TableRegister.HorizontalMetricsTable;
        for (var i = 0; i < used.Count; i++)
        {
            if (Math.Abs((metrics.GetAdvanceWidth(i + 1) * scale) - Width(used[i])) > 1e-9)
            {
                throw new InvalidOperationException("The subset of the replacement font does not hold the glyphs in the expected order.");
            }
        }
    }

    private DictionaryToken Descriptor(NameToken baseFont, IndirectReference file)
    {
        var header = font.TableRegister.HeaderTable;
        var horizontal = font.TableRegister.HorizontalHeaderTable;
        var os2 = font.TableRegister.Os2Table as UglyToad.PdfPig.Fonts.TrueType.Tables.Os2Version2To4OpenTypeTable;
        IToken Units(double value) => new NumericToken(Math.Round(value * scale * 1000));
        return new DictionaryToken(new Dictionary<NameToken, IToken>
        {
            [NameToken.Type] = NameToken.FontDescriptor,
            [NameToken.FontName] = baseFont,
            [NameToken.Flags] = new NumericToken(32),
            [NameToken.FontBbox] = new ArrayToken([Units(header.Bounds.Left), Units(header.Bounds.Bottom), Units(header.Bounds.Right), Units(header.Bounds.Top)]),
            [NameToken.ItalicAngle] = new NumericToken(0),
            [NameToken.Ascent] = Units(horizontal.Ascent),
            [NameToken.Descent] = Units(horizontal.Descent),
            [NameToken.CapHeight] = Units(os2?.CapHeight ?? horizontal.Ascent),
            [NameToken.StemV] = new NumericToken(80),
            [NameToken.FontFile2] = new IndirectReferenceToken(file),
        });
    }

    private static StreamToken Stream(byte[] data, Dictionary<NameToken, IToken> entries)
    {
        var packed = new MemoryStream();
        using (var zlib = new ZLibStream(packed, CompressionLevel.Optimal, true))
        {
            zlib.Write(data);
        }

        entries[NameToken.Filter] = NameToken.FlateDecode;
        entries[NameToken.Length] = new NumericToken(packed.Length);
        return new StreamToken(new DictionaryToken(entries), packed.ToArray());
    }

    /// <summary>The ToUnicode map, so that the inserted text can be read and searched again (ISO 32000-1, 9.10.3).</summary>
    private static string UnicodeMap(Dictionary<char, int> codes)
    {
        var map = new StringBuilder();
        map.Append("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n");
        map.Append("/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n");
        map.Append("/CMapName /Adobe-Identity-UCS def\n/CMapType 2 def\n");
        map.Append("1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
        foreach (var chunk in codes.Chunk(100))
        {
            map.Append(CultureInfo.InvariantCulture, $"{chunk.Length} beginbfchar\n");
            foreach (var (character, code) in chunk)
            {
                map.Append(CultureInfo.InvariantCulture, $"<{code:X4}> <{(int)character:X4}>\n");
            }

            map.Append("endbfchar\n");
        }

        map.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n");
        return map.ToString();
    }

    /// <summary>A subset tag of six capital letters, derived from the characters so that the same text gives the same file.</summary>
    private static string Tag(List<char> used)
    {
        var hash = 17u;
        foreach (var character in used)
        {
            hash = unchecked((hash * 31) + character);
        }

        var tag = new char[6];
        for (var i = 0; i < tag.Length; i++)
        {
            tag[i] = (char)('A' + (hash % 26));
            hash /= 26;
        }

        return new string(tag);
    }

    /// <summary>The embedded font: its dictionary and the code of every character.</summary>
    public sealed record Embedded(IndirectReferenceToken Font, IReadOnlyDictionary<char, int> Codes);
}

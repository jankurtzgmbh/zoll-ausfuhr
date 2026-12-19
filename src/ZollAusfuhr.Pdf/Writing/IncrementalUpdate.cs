using System.Globalization;
using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokens;
using UglyToad.PdfPig.Writer;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Appends changed and new objects to the end of a PDF file (ISO 32000-1, 7.5.6). The original bytes stay
/// untouched, so the original revision can always be recovered from the corrected file.
/// </summary>
internal sealed class IncrementalUpdate
{
    private readonly byte[] original;
    private readonly Structure structure;
    private readonly SortedDictionary<long, (int Generation, byte[] Body)> objects = [];
    private long nextNumber;

    public IncrementalUpdate(byte[] original, Structure structure)
    {
        this.original = original;
        this.structure = structure;
        nextNumber = structure.Trailer.Size;
    }

    /// <summary>Adds a new object and returns its reference.</summary>
    public IndirectReference Add(IToken token)
    {
        var reference = new IndirectReference(nextNumber++, 0);
        Replace(reference, token);
        return reference;
    }

    /// <summary>Stores a new version of an existing object.</summary>
    public void Replace(IndirectReference reference, IToken token)
    {
        var body = new MemoryStream();
        TokenWriter.Instance.WriteToken(token, body);
        objects[reference.ObjectNumber] = (reference.Generation, body.ToArray());
    }

    /// <summary>Returns the file with the update appended.</summary>
    public byte[] Write()
    {
        var previous = PreviousCrossReference();
        var output = new MemoryStream(original.Length + 4096);
        output.Write(original);
        if (original.Length > 0 && original[^1] is not (byte)'\n' and not (byte)'\r')
        {
            Ascii(output, "\n");
        }

        var offsets = new SortedDictionary<long, (int Generation, long Offset)>();
        foreach (var (number, (generation, body)) in objects)
        {
            offsets[number] = (generation, output.Position);
            Ascii(output, $"{number} {generation} obj\n");
            output.Write(body);
            Ascii(output, "\nendobj\n");
        }

        var crossReference = previous.IsStream ? WriteStream(output, offsets, previous.Offset) : WriteTable(output, offsets, previous.Offset);
        Ascii(output, $"startxref\n{crossReference}\n%%EOF\n");
        return output.ToArray();
    }

    private long WriteTable(MemoryStream output, SortedDictionary<long, (int Generation, long Offset)> offsets, long previous)
    {
        var start = output.Position;
        var table = new StringBuilder("xref\n");
        foreach (var (number, (generation, offset)) in offsets)
        {
            table.Append(CultureInfo.InvariantCulture, $"{number} 1\n{offset:D10} {generation:D5} n \n");
        }

        Ascii(output, table.ToString());
        Ascii(output, "trailer\n");
        TokenWriter.Instance.WriteToken(Trailer(nextNumber, previous), output);
        Ascii(output, "\n");
        return start;
    }

    private long WriteStream(MemoryStream output, SortedDictionary<long, (int Generation, long Offset)> offsets, long previous)
    {
        var start = output.Position;
        var number = nextNumber;
        offsets[number] = (0, start);
        var index = new List<IToken>();
        var data = new MemoryStream();
        foreach (var (objectNumber, (generation, offset)) in offsets)
        {
            index.Add(new NumericToken(objectNumber));
            index.Add(new NumericToken(1));
            data.WriteByte(1);
            data.Write([(byte)(offset >> 24), (byte)(offset >> 16), (byte)(offset >> 8), (byte)offset]);
            data.Write([(byte)(generation >> 8), (byte)generation]);
        }

        var dictionary = Trailer(number + 1, previous).Data
            .ToDictionary(pair => NameToken.Create(pair.Key), pair => pair.Value);
        dictionary[NameToken.Type] = NameToken.Xref;
        dictionary[NameToken.W] = new ArrayToken([new NumericToken(1), new NumericToken(4), new NumericToken(2)]);
        dictionary[NameToken.Index] = new ArrayToken(index);
        dictionary[NameToken.Length] = new NumericToken(data.Length);
        Ascii(output, $"{number} 0 obj\n");
        TokenWriter.Instance.WriteToken(new StreamToken(new DictionaryToken(dictionary), data.ToArray()), output);
        Ascii(output, "\nendobj\n");
        return start;
    }

    private DictionaryToken Trailer(long size, long previous)
    {
        var trailer = structure.Trailer;
        var entries = new Dictionary<NameToken, IToken>
        {
            [NameToken.Size] = new NumericToken(size),
            [NameToken.Root] = new IndirectReferenceToken(trailer.Root),
            [NameToken.Prev] = new NumericToken(previous),
        };
        if (trailer.Info is not null)
        {
            entries[NameToken.Info] = trailer.Info;
        }

        if (trailer.Identifier is { Count: 2 } identifier)
        {
            entries[NameToken.Id] = new ArrayToken(identifier.Cast<IToken>().ToArray());
        }

        return new DictionaryToken(entries);
    }

    private (long Offset, bool IsStream) PreviousCrossReference()
    {
        // The update must point to the cross-reference section that the file itself names, not to one a lenient reader repaired.
        var tail = Encoding.Latin1.GetString(original, Math.Max(0, original.Length - 1024), Math.Min(1024, original.Length));
        var at = tail.LastIndexOf("startxref", StringComparison.Ordinal);
        if (at < 0 || !long.TryParse(tail.AsSpan(at + 9).Trim().ToString().Split('\n', '\r')[0].Trim(), CultureInfo.InvariantCulture, out var offset)
            || offset <= 0 || offset >= original.Length)
        {
            throw new FormatException("The file does not name its cross-reference section.");
        }

        var head = Encoding.Latin1.GetString(original, (int)offset, (int)Math.Min(64, original.Length - offset));
        if (head.StartsWith("xref", StringComparison.Ordinal))
        {
            return (offset, false);
        }

        if (head.Length > 0 && char.IsAsciiDigit(head[0]) && head.Contains(" obj", StringComparison.Ordinal))
        {
            return (offset, true);
        }

        throw new FormatException("The cross-reference section of the file is not where the file says.");
    }

    private static void Ascii(Stream output, string text) => output.Write(Encoding.ASCII.GetBytes(text));
}

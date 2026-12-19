using System.Globalization;
using System.Text;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Removes single glyphs from text operators. A removed glyph becomes a <c>TJ</c> adjustment of its own width,
/// so every other glyph keeps its exact position and the rest of the stream stays byte for byte as it was.
/// </summary>
internal static class ContentStreamEditor
{
    public static byte[] Remove(byte[] content, IReadOnlyList<ContentOperation> operations, IReadOnlyCollection<ShownGlyph> removed)
    {
        var output = new MemoryStream(content.Length + 64);
        var position = 0;
        foreach (var group in removed.GroupBy(glyph => glyph.Operation).OrderBy(group => group.Key))
        {
            var operation = operations[group.Key];
            output.Write(content, position, operation.Start - position);
            output.Write(Encoding.ASCII.GetBytes("\n" + Rewrite(operation, group.ToList())));
            position = operation.End;
        }

        output.Write(content, position, content.Length - position);
        return output.ToArray();
    }

    private static string Rewrite(ContentOperation operation, List<ShownGlyph> removed)
    {
        var operands = operation.Operands;
        return operation.Operator switch
        {
            "Tj" => Array([operands[0]], 0, removed),
            "'" => "T* " + Array([operands[0]], 0, removed),
            "\"" => $"{Number(operands[0])} Tw {Number(operands[1])} Tc T* " + Array([operands[2]], 2, removed),
            "TJ" => Array(((ArrayToken)operands[0]).Data, 0, removed),
            _ => throw new InvalidOperationException($"Operator {operation.Operator} shows no text."),
        };
    }

    private static string Array(IReadOnlyList<IToken> elements, int firstElement, List<ShownGlyph> removed)
    {
        var builder = new StringBuilder("[");
        for (var i = 0; i < elements.Count; i++)
        {
            var element = firstElement + i;
            var bytes = TextLayout.StringBytes(elements[i]);
            if (bytes is null)
            {
                builder.Append(Number(elements[i])).Append(' ');
                continue;
            }

            var gaps = removed.Where(glyph => glyph.Element == element).OrderBy(glyph => glyph.ByteStart).ToList();
            var kept = 0;
            foreach (var gap in gaps)
            {
                AppendHex(builder, bytes.AsSpan(kept, gap.ByteStart - kept));
                builder.Append(Format(gap.Shift)).Append(' ');
                kept = gap.ByteStart + gap.ByteLength;
            }

            AppendHex(builder, bytes.AsSpan(kept));
        }

        return builder.Append("] TJ").ToString();
    }

    private static void AppendHex(StringBuilder builder, ReadOnlySpan<byte> bytes)
    {
        if (!bytes.IsEmpty)
        {
            builder.Append('<').Append(Convert.ToHexString(bytes)).Append("> ");
        }
    }

    private static string Number(IToken token) =>
        token is NumericToken number ? Format(number.Double) : throw new InvalidOperationException("A text operand is not a number.");

    private static string Format(double value) => value.ToString("0.#####", CultureInfo.InvariantCulture);
}

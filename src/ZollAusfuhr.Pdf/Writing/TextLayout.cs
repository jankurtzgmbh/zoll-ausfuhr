using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.PdfFonts;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Follows the text operators of one content stream and computes where every glyph stands (ISO 32000-1, 9.4).
/// Glyphs whose position cannot be known (unknown font, text in form XObjects) are left out; the caller then
/// does not find the text it wants to change and stops.
/// </summary>
internal sealed class TextLayout
{
    private readonly Func<string, IFont?> fonts;
    private readonly double pageHeight;
    private readonly List<ShownGlyph> glyphs = [];
    private readonly Stack<TextState> saved = new();
    private TextState state;
    private TransformationMatrix textMatrix = TransformationMatrix.Identity;
    private TransformationMatrix lineMatrix = TransformationMatrix.Identity;
    private bool positionKnown = true;

    private TextLayout(Func<string, IFont?> fonts, TransformationMatrix initialMatrix, double pageHeight)
    {
        this.fonts = fonts;
        this.pageHeight = pageHeight;
        state = new TextState { Ctm = initialMatrix };
    }

    /// <summary>Computes the glyphs of a content stream.</summary>
    /// <param name="operations">The operations of the stream.</param>
    /// <param name="fonts">Finds the font of a resource name.</param>
    /// <param name="initialMatrix">The matrix from user space to the coordinates of the text reader.</param>
    /// <param name="pageHeight">The page height, to measure baselines from the upper edge.</param>
    public static IReadOnlyList<ShownGlyph> Glyphs(
        IReadOnlyList<ContentOperation> operations, Func<string, IFont?> fonts, TransformationMatrix initialMatrix, double pageHeight)
    {
        var layout = new TextLayout(fonts, initialMatrix, pageHeight);
        for (var i = 0; i < operations.Count; i++)
        {
            layout.Apply(i, operations[i]);
        }

        return layout.glyphs;
    }

    private void Apply(int index, ContentOperation operation)
    {
        var operands = operation.Operands;
        switch (operation.Operator)
        {
            case "q":
                saved.Push(state);
                break;
            case "Q":
                state = saved.Count > 0 ? saved.Pop() : state;
                break;
            case "cm" when Numbers(operands, 6) is { } m:
                state = state with { Ctm = TransformationMatrix.FromValues(m[0], m[1], m[2], m[3], m[4], m[5]).Multiply(state.Ctm) };
                break;
            case "BT":
                SetLine(TransformationMatrix.Identity);
                break;
            case "Tf" when operands.Count == 2 && operands[0] is NameToken name && operands[1] is NumericToken size:
                state = state with { Font = name.Data, FontSize = size.Double };
                break;
            case "Tc" when Numbers(operands, 1) is { } v:
                state = state with { CharacterSpacing = v[0] };
                break;
            case "Tw" when Numbers(operands, 1) is { } v:
                state = state with { WordSpacing = v[0] };
                break;
            case "Tz" when Numbers(operands, 1) is { } v:
                state = state with { HorizontalScaling = v[0] / 100 };
                break;
            case "TL" when Numbers(operands, 1) is { } v:
                state = state with { Leading = v[0] };
                break;
            case "Ts" when Numbers(operands, 1) is { } v:
                state = state with { Rise = v[0] };
                break;
            case "Td" when Numbers(operands, 2) is { } v:
                SetLine(lineMatrix.Translate(v[0], v[1]));
                break;
            case "TD" when Numbers(operands, 2) is { } v:
                state = state with { Leading = -v[1] };
                SetLine(lineMatrix.Translate(v[0], v[1]));
                break;
            case "Tm" when Numbers(operands, 6) is { } m:
                SetLine(TransformationMatrix.FromValues(m[0], m[1], m[2], m[3], m[4], m[5]));
                break;
            case "T*":
                NextLine();
                break;
            case "Tj" when operands.Count == 1:
                Show(index, 0, operands[0]);
                break;
            case "'" when operands.Count == 1:
                NextLine();
                Show(index, 0, operands[0]);
                break;
            case "\"" when operands.Count == 3 && Numbers(operands.Take(2).ToArray(), 2) is { } v:
                state = state with { WordSpacing = v[0], CharacterSpacing = v[1] };
                NextLine();
                Show(index, 2, operands[2]);
                break;
            case "TJ" when operands.Count == 1 && operands[0] is ArrayToken array:
                ShowArray(index, array);
                break;
            case "gs":
                // An ExtGState may set a font; such text cannot be placed reliably.
                break;
        }
    }

    private void SetLine(TransformationMatrix matrix)
    {
        lineMatrix = matrix;
        textMatrix = matrix;
        positionKnown = true;
    }

    private void NextLine() => SetLine(lineMatrix.Translate(0, -state.Leading));

    private void ShowArray(int index, ArrayToken array)
    {
        for (var i = 0; i < array.Length; i++)
        {
            if (array[i] is NumericToken adjustment)
            {
                var tx = -adjustment.Double / 1000 * state.FontSize * state.HorizontalScaling;
                textMatrix = textMatrix.Translate(tx, 0);
            }
            else
            {
                Show(index, i, array[i]);
            }
        }
    }

    private void Show(int index, int element, IToken token)
    {
        var bytes = StringBytes(token);
        var font = state.Font is null ? null : fonts(state.Font);
        if (bytes is null || font is null || font.IsVertical || state.FontSize == 0)
        {
            positionKnown = false;
            return;
        }

        var input = new MemoryInputBytes(bytes);
        var offset = 0;
        while (input.MoveNext())
        {
            var code = font.ReadCharacterCode(input, out var length);
            AddGlyph(index, element, offset, length, font, code);
            offset += length;
        }
    }

    private void AddGlyph(int index, int element, int offset, int length, IFont font, int code)
    {
        var width = font.GetBoundingBox(code).Width;
        var spacing = state.CharacterSpacing + (code == ' ' && length == 1 ? state.WordSpacing : 0);
        if (positionKnown)
        {
            var rendering = TransformationMatrix.FromValues(state.FontSize * state.HorizontalScaling, 0, 0, state.FontSize, 0, state.Rise);
            var toPage = rendering.Multiply(textMatrix).Multiply(state.Ctm);
            var start = toPage.Transform(new PdfPoint(0, 0));
            var end = toPage.Transform(new PdfPoint(width, 0));
            var text = font.TryGetUnicode(code, out var unicode) && unicode is not null ? unicode : string.Empty;
            var shift = -((width * 1000) + (spacing * 1000 / state.FontSize));
            glyphs.Add(new ShownGlyph(index, element, offset, length, shift, start.X, end.X, pageHeight - start.Y, text, state.Font!, code, width));
        }

        textMatrix = textMatrix.Translate(((width * state.FontSize) + spacing) * state.HorizontalScaling, 0);
    }

    internal static byte[]? StringBytes(IToken token) => token switch
    {
        HexToken hex => hex.Bytes.ToArray(),
        StringToken text => text.GetBytes(),
        _ => null,
    };

    private static double[]? Numbers(IReadOnlyList<IToken> operands, int count)
    {
        if (operands.Count != count)
        {
            return null;
        }

        var values = new double[count];
        for (var i = 0; i < count; i++)
        {
            if (operands[i] is not NumericToken number)
            {
                return null;
            }

            values[i] = number.Double;
        }

        return values;
    }
}

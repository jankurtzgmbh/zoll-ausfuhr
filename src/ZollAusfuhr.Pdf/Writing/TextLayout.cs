using System.Globalization;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.PdfFonts;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Follows the text operators of one content stream and computes where every glyph stands (ISO 32000-1, 9.4).
/// Glyphs whose position cannot be known (unknown font, text in form XObjects) are left out; the caller then
/// does not find the text it wants to change and stops. It also notes glyphs that are read but not seen: render
/// mode 3 to 7, a fill opacity of 0, or a place outside the bounding box of the clipping path.
/// </summary>
internal sealed class TextLayout
{
    private const double ClipTolerance = 0.5;

    private readonly Func<string, IFont?> fonts;
    private readonly Func<string, bool> transparent;
    private readonly double pageHeight;
    private readonly List<ShownGlyph> glyphs = [];
    private readonly Stack<TextState> saved = new();
    private TextState state;
    private TransformationMatrix textMatrix = TransformationMatrix.Identity;
    private TransformationMatrix lineMatrix = TransformationMatrix.Identity;
    private bool positionKnown = true;
    private PdfRectangle? path;
    private bool clipPending;

    private TextLayout(Func<string, IFont?> fonts, Func<string, bool> transparent, TransformationMatrix initialMatrix, double pageHeight)
    {
        this.fonts = fonts;
        this.transparent = transparent;
        this.pageHeight = pageHeight;
        state = new TextState { Ctm = initialMatrix };
    }

    /// <summary>Computes the glyphs of a content stream.</summary>
    /// <param name="operations">The operations of the stream.</param>
    /// <param name="fonts">Finds the font of a resource name.</param>
    /// <param name="initialMatrix">The matrix from user space to the coordinates of the text reader.</param>
    /// <param name="pageHeight">The page height, to measure baselines from the upper edge.</param>
    /// <param name="transparent">Tells whether the <c>ExtGState</c> of a resource name sets the fill opacity to 0; null: none does.</param>
    public static IReadOnlyList<ShownGlyph> Glyphs(
        IReadOnlyList<ContentOperation> operations, Func<string, IFont?> fonts, TransformationMatrix initialMatrix, double pageHeight,
        Func<string, bool>? transparent = null)
    {
        var layout = new TextLayout(fonts, transparent ?? (_ => false), initialMatrix, pageHeight);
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
            case "Tr" when Numbers(operands, 1) is { } v:
                state = state with { RenderMode = (int)v[0] };
                break;
            case "gs" when operands.Count == 1 && operands[0] is NameToken graphicsState:
                // An ExtGState may also set a font; such text cannot be placed reliably and is not handled.
                state = state with { Transparent = transparent(graphicsState.Data) };
                break;
            case "m" or "l" when Numbers(operands, 2) is { } p:
                AddToPath(p[0], p[1]);
                break;
            case "c" when Numbers(operands, 6) is { } p:
                AddToPath(p[0], p[1]);
                AddToPath(p[2], p[3]);
                AddToPath(p[4], p[5]);
                break;
            case "v" or "y" when Numbers(operands, 4) is { } p:
                AddToPath(p[0], p[1]);
                AddToPath(p[2], p[3]);
                break;
            case "re" when Numbers(operands, 4) is { } r:
                AddToPath(r[0], r[1]);
                AddToPath(r[0] + r[2], r[1] + r[3]);
                break;
            case "W" or "W*":
                clipPending = true;
                break;
            case "n" or "S" or "s" or "f" or "F" or "f*" or "B" or "B*" or "b" or "b*":
                EndPath();
                break;
        }
    }

    // The bounding box of the path in the coordinates of the page; a clip is its bounding box, so only text clearly outside counts as clipped.
    private void AddToPath(double x, double y)
    {
        var point = state.Ctm.Transform(new PdfPoint(x, y));
        path = path is { } box
            ? new PdfRectangle(Math.Min(box.Left, point.X), Math.Min(box.Bottom, point.Y), Math.Max(box.Right, point.X), Math.Max(box.Top, point.Y))
            : new PdfRectangle(point.X, point.Y, point.X, point.Y);
    }

    private void EndPath()
    {
        if (clipPending)
        {
            var box = path ?? new PdfRectangle(0, 0, 0, 0);
            state = state with { Clip = state.Clip is { } clip ? Intersect(clip, box) : box };
        }

        path = null;
        clipPending = false;
    }

    private static PdfRectangle Intersect(PdfRectangle a, PdfRectangle b)
    {
        var left = Math.Max(a.Left, b.Left);
        var bottom = Math.Max(a.Bottom, b.Bottom);
        return new PdfRectangle(left, bottom, Math.Max(left, Math.Min(a.Right, b.Right)), Math.Max(bottom, Math.Min(a.Top, b.Top)));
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
            var top = toPage.Transform(new PdfPoint(0, 1));
            var text = font.TryGetUnicode(code, out var unicode) && unicode is not null ? unicode : string.Empty;
            var shift = -((width * 1000) + (spacing * 1000 / state.FontSize));
            glyphs.Add(new ShownGlyph(index, element, offset, length, shift, start.X, end.X, pageHeight - start.Y, text, state.Font!, code, width, Hidden(start, end, top)));
        }

        textMatrix = textMatrix.Translate(((width * state.FontSize) + spacing) * state.HorizontalScaling, 0);
    }

    /// <summary>Why a glyph is not seen, or null. Clipping counts only if the glyph (baseline to one em above) lies wholly outside the clip's bounding box.</summary>
    private string? Hidden(PdfPoint start, PdfPoint end, PdfPoint top)
    {
        if (state.RenderMode is < 0 or > 2)
        {
            return string.Create(CultureInfo.InvariantCulture, $"render mode {state.RenderMode}");
        }

        if (state.Transparent)
        {
            return "fill opacity 0";
        }

        if (state.Clip is { } clip)
        {
            var left = Math.Min(Math.Min(start.X, end.X), top.X);
            var right = Math.Max(Math.Max(start.X, end.X), top.X);
            var bottom = Math.Min(Math.Min(start.Y, end.Y), top.Y);
            var upper = Math.Max(Math.Max(start.Y, end.Y), top.Y);
            if (right < clip.Left - ClipTolerance || left > clip.Right + ClipTolerance || upper < clip.Bottom - ClipTolerance || bottom > clip.Top + ClipTolerance)
            {
                return "outside the clipping path";
            }
        }

        return null;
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

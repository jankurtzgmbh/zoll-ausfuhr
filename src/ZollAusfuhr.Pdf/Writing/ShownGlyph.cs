namespace ZollAusfuhr.Pdf.Writing;

/// <summary>A glyph that a text operator shows, with its place in the content stream and on the page.</summary>
/// <param name="Operation">The index of the operation.</param>
/// <param name="Element">The index of the string among the operands (for <c>TJ</c> the index in the array).</param>
/// <param name="ByteStart">The offset of the character code in the string.</param>
/// <param name="ByteLength">The length of the character code.</param>
/// <param name="Shift">The <c>TJ</c> adjustment that moves the text position exactly as far as the glyph does.</param>
/// <param name="Left">The start of the glyph on the baseline.</param>
/// <param name="Right">The end of the glyph on the baseline.</param>
/// <param name="Baseline">The baseline, measured from the upper page edge.</param>
/// <param name="Text">The text of the glyph, empty if the font does not say.</param>
/// <param name="Font">The resource name of the font.</param>
/// <param name="Code">The character code, read from <paramref name="ByteLength"/> bytes, most significant first.</param>
/// <param name="Width">The width of the glyph per unit of font size, without character and word spacing.</param>
/// <param name="Hidden">Why the glyph is not seen although the reader reads it (render mode, clipping, transparency); null if it is painted.</param>
internal sealed record ShownGlyph(
    int Operation,
    int Element,
    int ByteStart,
    int ByteLength,
    double Shift,
    double Left,
    double Right,
    double Baseline,
    string Text,
    string Font,
    int Code,
    double Width,
    string? Hidden = null)
{
    public double Center => (Left + Right) / 2;
}

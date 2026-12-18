using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.PdfFonts;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Tests.Writing;

/// <summary>A simple font for tests: one byte per character, every glyph half a unit wide, "i" a quarter.</summary>
internal sealed class FixedWidthFont : IFont
{
    public NameToken? Name { get; } = NameToken.Create("Fixed");

    public bool IsVertical => false;

    public FontDetails Details { get; } = new("Fixed", false, 400, false);

    public int ReadCharacterCode(IInputBytes bytes, out int codeLength)
    {
        codeLength = 1;
        return bytes.CurrentByte;
    }

    public bool TryGetUnicode(int characterCode, [NotNullWhen(true)] out string? value)
    {
        value = ((char)characterCode).ToString();
        return true;
    }

    public CharacterBoundingBox GetBoundingBox(int characterCode)
    {
        var width = characterCode == 'i' ? 0.25 : 0.5;
        // PdfPig keeps the constructor internal; the test font builds the box the way PdfPig's own fonts do.
        return (CharacterBoundingBox)Activator.CreateInstance(
            typeof(CharacterBoundingBox), BindingFlags.Instance | BindingFlags.NonPublic, null, [new PdfRectangle(0, 0, width, 0.7), width], null)!;
    }

    public TransformationMatrix GetFontMatrix() => TransformationMatrix.FromValues(0.001, 0, 0, 0.001, 0, 0);

    public double GetDescent() => -0.2;

    public double GetAscent() => 0.8;

    public bool TryGetPath(int characterCode, [NotNullWhen(true)] out IReadOnlyList<PdfSubpath>? path)
    {
        path = null;
        return false;
    }

    public bool TryGetNormalisedPath(int characterCode, [NotNullWhen(true)] out IReadOnlyList<PdfSubpath>? path)
    {
        path = null;
        return false;
    }
}

using UglyToad.PdfPig.Core;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>The part of the graphics state that places text and decides whether it is seen; <c>q</c> saves and <c>Q</c> restores it.</summary>
internal sealed record TextState
{
    public TransformationMatrix Ctm { get; init; } = TransformationMatrix.Identity;

    public string? Font { get; init; }

    public double FontSize { get; init; }

    public double CharacterSpacing { get; init; }

    public double WordSpacing { get; init; }

    public double HorizontalScaling { get; init; } = 1;

    public double Leading { get; init; }

    public double Rise { get; init; }

    /// <summary>The text render mode (<c>Tr</c>): 0 to 2 paint, 3 paints nothing, 4 to 7 add the text to the clipping path.</summary>
    public int RenderMode { get; init; }

    /// <summary>The bounding box of the clipping path in the coordinates of <see cref="Ctm"/>'s target; null while nothing is clipped.</summary>
    public PdfRectangle? Clip { get; init; }

    /// <summary>Whether an <c>ExtGState</c> set the fill opacity (<c>/ca</c>) to 0.</summary>
    public bool Transparent { get; init; }
}

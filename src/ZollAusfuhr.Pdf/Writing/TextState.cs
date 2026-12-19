using UglyToad.PdfPig.Core;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>The part of the graphics state that places text; <c>q</c> saves and <c>Q</c> restores it.</summary>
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
}

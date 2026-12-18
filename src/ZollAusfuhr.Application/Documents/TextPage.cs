namespace ZollAusfuhr.Application.Documents;

/// <summary>The text of one document page.</summary>
/// <param name="Number">The page number, starting at 1.</param>
/// <param name="Width">The page width in points.</param>
/// <param name="Height">The page height in points.</param>
/// <param name="Lines">The lines from top to bottom.</param>
public sealed record TextPage(int Number, double Width, double Height, IReadOnlyList<TextLine> Lines);

namespace ZollAusfuhr.Application.Documents;

/// <summary>A word read from a document page with its position in points.</summary>
/// <param name="Text">The characters of the word, without white space.</param>
/// <param name="Left">The distance of the left edge from the left page edge.</param>
/// <param name="Right">The distance of the right edge from the left page edge.</param>
/// <param name="Top">The distance of the baseline from the upper page edge.</param>
/// <param name="FontSize">The font size.</param>
public sealed record TextWord(string Text, double Left, double Right, double Top, double FontSize);

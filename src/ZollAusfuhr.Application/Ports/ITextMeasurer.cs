namespace ZollAusfuhr.Application.Ports;

/// <summary>Measures text in the font of a printed word, so that a corrected text can be wrapped like the original.</summary>
public interface ITextMeasurer
{
    /// <summary>Returns the width of a text.</summary>
    /// <param name="page">The page of the word whose font is used.</param>
    /// <param name="left">The left edge of that word.</param>
    /// <param name="baseline">The baseline of that word, measured from the upper page edge.</param>
    /// <param name="text">The text to measure.</param>
    /// <param name="fontSize">The font size of the text.</param>
    /// <returns>The width in points.</returns>
    double Width(int page, double left, double baseline, string text, double fontSize);
}

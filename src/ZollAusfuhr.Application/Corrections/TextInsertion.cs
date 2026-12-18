namespace ZollAusfuhr.Application.Corrections;

/// <summary>New text for the corrected file. It is written in the font of the printed word at <see cref="StyleLeft"/>/<see cref="StyleBaseline"/>.</summary>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="Left">The left edge of the text.</param>
/// <param name="Baseline">The baseline, measured from the upper page edge.</param>
/// <param name="Text">The text to write.</param>
/// <param name="FontSize">The font size in points.</param>
/// <param name="StyleLeft">The left edge of the printed word whose font, colour and render mode are copied.</param>
/// <param name="StyleBaseline">The baseline of that word.</param>
public sealed record TextInsertion(int Page, double Left, double Baseline, string Text, double FontSize, double StyleLeft, double StyleBaseline);

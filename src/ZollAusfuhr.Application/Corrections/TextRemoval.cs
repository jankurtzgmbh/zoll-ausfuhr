namespace ZollAusfuhr.Application.Corrections;

/// <summary>Printed text that the corrected file no longer shows. Positions are in points; the baseline is measured from the upper page edge.</summary>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="Left">The left edge of the text.</param>
/// <param name="Right">The right edge of the text.</param>
/// <param name="Baseline">The baseline of the text.</param>
/// <param name="Text">The text as read; the writer checks that this is what stands there.</param>
public sealed record TextRemoval(int Page, double Left, double Right, double Baseline, string Text);

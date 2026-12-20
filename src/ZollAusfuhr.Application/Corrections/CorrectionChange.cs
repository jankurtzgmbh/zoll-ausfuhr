namespace ZollAusfuhr.Application.Corrections;

/// <summary>
/// One place of the invoice that the correction changes, for showing the change on the page: printed text that goes
/// (<see cref="IsInsertion"/> is <see langword="false"/>, the place lies on the original) or new text that comes (the place lies on the corrected file).
/// Positions are in points; the baseline is measured from the upper page edge.
/// </summary>
/// <param name="Step">The number of the correction step (counted over the whole document) that the change belongs to; removed and new text of one step share it.</param>
/// <param name="Kind">What the change is about.</param>
/// <param name="IsInsertion">Whether the text is new (corrected file) or removed (original).</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="Left">The left edge of the text.</param>
/// <param name="Right">The right edge of the text.</param>
/// <param name="Baseline">The baseline of the text.</param>
/// <param name="FontSize">The font size in points (of the printed word for removed text).</param>
/// <param name="Text">The text that is removed or inserted.</param>
public sealed record CorrectionChange(int Step, CorrectionKind Kind, bool IsInsertion, int Page, double Left, double Right, double Baseline, double FontSize, string Text);

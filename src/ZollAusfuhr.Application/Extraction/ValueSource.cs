namespace ZollAusfuhr.Application.Extraction;

/// <summary>
/// The place in the document where an extracted value is printed, so that every value stays traceable.
/// Positions are in points; <paramref name="Top"/> is the baseline measured from the upper page edge.
/// </summary>
/// <param name="Field">The path of the value inside the invoice, see <see cref="InvoiceFieldNames"/>.</param>
/// <param name="Page">The page number, starting at 1.</param>
/// <param name="Left">The left edge of the text.</param>
/// <param name="Right">The right edge of the text.</param>
/// <param name="Top">The baseline of the text.</param>
/// <param name="Text">The text as printed.</param>
public sealed record ValueSource(string Field, int Page, double Left, double Right, double Top, string Text);

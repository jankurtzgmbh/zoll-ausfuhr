namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>
/// The place on a page where a value of the invoice was read, as a rectangle around the printed text. The PDF view draws it over the page.
/// All positions are in points (1/72 inch), measured from the upper left corner of the page, like the reading of the PDF.
/// </summary>
/// <param name="Field">The path of the value in the document, e.g. <c>invoices[0].items[2].hsCode</c>.</param>
/// <param name="Label">The German name of the value, e.g. „Position 3: Warennummer“.</param>
/// <param name="Text">The text as printed.</param>
/// <param name="Page">The page, starting at 1.</param>
/// <param name="Left">The left edge.</param>
/// <param name="Top">The upper edge.</param>
/// <param name="Right">The right edge.</param>
/// <param name="Bottom">The lower edge.</param>
public sealed record SourceMark(string Field, string Label, string Text, int Page, double Left, double Top, double Right, double Bottom)
{
    /// <summary>Gets the width of the rectangle in points.</summary>
    public double Width => Right - Left;

    /// <summary>Gets the height of the rectangle in points.</summary>
    public double Height => Bottom - Top;

    /// <summary>Gets whether the point lies inside the rectangle.</summary>
    /// <param name="x">The distance from the left page edge in points.</param>
    /// <param name="y">The distance from the upper page edge in points.</param>
    public bool Contains(double x, double y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

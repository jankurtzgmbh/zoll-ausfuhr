namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>The size of a page in points (1/72 inch), as the page is shown (crop box, turned by its rotation).</summary>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public sealed record PageSize(double Width, double Height);

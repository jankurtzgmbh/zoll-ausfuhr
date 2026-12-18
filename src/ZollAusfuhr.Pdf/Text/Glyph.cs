namespace ZollAusfuhr.Pdf.Text;

/// <summary>A character on a page in the order of the content stream; <paramref name="Top"/> is the baseline from the upper edge.</summary>
internal readonly record struct Glyph(string Text, double Left, double Right, double Top, double FontSize);

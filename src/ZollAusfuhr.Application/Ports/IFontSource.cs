namespace ZollAusfuhr.Application.Ports;

/// <summary>
/// Finds an installed font for the name of a font of an invoice, so that text inserted into the invoice can be set in the same font
/// as the text around it even if the invoice does not contain the letters that are needed.
/// </summary>
public interface IFontSource
{
    /// <summary>Looks for the installed font that has the name of a font of an invoice.</summary>
    /// <param name="fontName">The base font name as the PDF gives it, e.g. <c>ABCDEF+Arial-BoldMT</c>; a subset tag is ignored.</param>
    /// <returns>The font file, or null if no installed font has that name. The same file always gives the same object.</returns>
    InstalledFont? Find(string fontName);
}

/// <summary>A font file of the computer.</summary>
/// <param name="Name">The name of the font without subset tag (for the PDF and the export log), e.g. <c>Arial-BoldMT</c>.</param>
/// <param name="Program">The bytes of the file.</param>
public sealed record InstalledFont(string Name, byte[] Program)
{
    /// <summary>A source that knows no fonts: all inserted text that the invoice cannot show is set in the font that comes with the application.</summary>
    public static IFontSource None { get; } = new NoFonts();

    private sealed class NoFonts : IFontSource
    {
        public InstalledFont? Find(string fontName) => null;
    }
}

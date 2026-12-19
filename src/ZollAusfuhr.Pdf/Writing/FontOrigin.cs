namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Where the font of an inserted text comes from.</summary>
internal enum FontOrigin
{
    /// <summary>The font of the invoice itself (its glyphs are already embedded).</summary>
    Document,

    /// <summary>A font installed on the computer, embedded as a subset.</summary>
    Installed,

    /// <summary>Noto Sans, which comes with the application, embedded as a subset.</summary>
    Bundled,
}

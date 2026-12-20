using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop.Presentation.PdfView;

/// <summary>
/// The limits of the PDF view. A PDF that comes from outside can claim any page count and any page size; the view draws every page as a picture
/// of 4 bytes per pixel, so the size of that picture, not the size of the file, decides how much memory a page needs.
/// </summary>
public static class PdfLimits
{
    /// <summary>The largest file that is shown (100 MB, as the file is read into memory first).</summary>
    public const long MaxFileBytes = 100L * 1024 * 1024;

    /// <summary>The largest number of pages that are shown.</summary>
    public const int MaxPages = 300;

    /// <summary>The longest side of a page that is shown, in points (200 inches).</summary>
    public const double MaxPageSidePoints = 14400;

    /// <summary>The widest picture of a page, in pixels.</summary>
    public const int MaxPictureWidth = 4000;

    /// <summary>The highest picture of a page, in pixels.</summary>
    public const int MaxPictureHeight = 8000;

    /// <summary>The most pixels of one picture (24 million, about 96 MB).</summary>
    public const long MaxPicturePixels = 24_000_000;

    /// <summary>Tells whether the sizes of the pages can be shown.</summary>
    /// <param name="pages">The size of every page in points.</param>
    /// <returns><see langword="true"/> if there are pages, not too many, and each has a finite size within the limit.</returns>
    public static bool AreShowable(IReadOnlyList<PageSize> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        return pages.Count is > 0 and <= MaxPages && pages.All(IsShowable);
    }

    /// <summary>Gets the size of the picture for a page shown at a size on the screen. The page keeps its proportions.</summary>
    /// <param name="shownWidth">The width of the page on the screen in pixels.</param>
    /// <param name="shownHeight">The height of the page on the screen in pixels.</param>
    /// <returns>The size of the picture: as shown, or smaller where the limits ask for it; at least 1 × 1.</returns>
    public static (int Width, int Height) FitPicture(int shownWidth, int shownHeight)
    {
        var width = Math.Max(shownWidth, 1);
        var height = Math.Max(shownHeight, 1);
        var factor = Math.Min(1.0, Math.Min((double)MaxPictureWidth / width, (double)MaxPictureHeight / height));
        factor = Math.Min(factor, Math.Sqrt((double)MaxPicturePixels / ((double)width * height)));
        return (Math.Max((int)Math.Floor(width * factor), 1), Math.Max((int)Math.Floor(height * factor), 1));
    }

    private static bool IsShowable(PageSize page) =>
        double.IsFinite(page.Width) && double.IsFinite(page.Height)
        && page.Width >= 1 && page.Height >= 1
        && page.Width <= MaxPageSidePoints && page.Height <= MaxPageSidePoints;
}

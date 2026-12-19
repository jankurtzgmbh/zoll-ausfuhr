namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>Fits a logo into its box the way <c>docs/ui-guidelines.md</c> 2.1 asks: whole, never stretched or cropped (<em>contain</em>).</summary>
public static class LogoFit
{
    /// <summary>Calculates the size of the logo inside a box.</summary>
    /// <param name="width">The width of the logo in pixels.</param>
    /// <param name="height">The height of the logo in pixels.</param>
    /// <param name="boxWidth">The width of the box.</param>
    /// <param name="boxHeight">The height of the box.</param>
    /// <returns>The size of the logo: as large as fits, with the proportions kept, and at least one unit in each direction.</returns>
    public static (int Width, int Height) Contain(int width, int height, int boxWidth, int boxHeight)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(boxWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(boxHeight);

        var scale = Math.Min((double)boxWidth / width, (double)boxHeight / height);
        return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }
}

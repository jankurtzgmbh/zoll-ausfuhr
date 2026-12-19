namespace ZollAusfuhr.Desktop.Presentation.Theming;

/// <summary>Contrast between two colours as defined by WCAG 2.x.</summary>
public static class Contrast
{
    /// <summary>The minimum contrast for text (WCAG AA, normal text), required by <c>docs/ui-guidelines.md</c>.</summary>
    public const double MinimumForText = 4.5;

    /// <summary>Gets the contrast ratio of two colours, from 1 (equal) to 21 (black on white).</summary>
    public static double Ratio(Rgb first, Rgb second)
    {
        var a = first.RelativeLuminance;
        var b = second.RelativeLuminance;
        var lighter = Math.Max(a, b);
        var darker = Math.Min(a, b);
        return (lighter + 0.05) / (darker + 0.05);
    }
}

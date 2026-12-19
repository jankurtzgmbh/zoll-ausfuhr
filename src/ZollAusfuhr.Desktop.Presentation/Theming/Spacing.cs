namespace ZollAusfuhr.Desktop.Presentation.Theming;

/// <summary>
/// The spacing grid of the desktop application: every margin and padding is a multiple of 8 logical pixels
/// (scaled with the DPI by WinForms). Forms take their spacing from here, never from literals.
/// </summary>
public static class Spacing
{
    /// <summary>The grid unit in logical pixels.</summary>
    public const int Unit = 8;

    /// <summary>Half a unit, only for the gap between a symbol and its word.</summary>
    public const int Half = Unit / 2;

    /// <summary>Space between related controls.</summary>
    public const int Small = Unit;

    /// <summary>Space between groups and around the content of an area.</summary>
    public const int Medium = 2 * Unit;

    /// <summary>Space around the content of a window.</summary>
    public const int Large = 3 * Unit;

    /// <summary>Height of the tenant logo box in the header (<c>docs/ui-guidelines.md</c> 2.1).</summary>
    public const int HeaderLogoHeight = 6 * Unit;

    /// <summary>Maximum width of the tenant logo box in the header (<c>docs/ui-guidelines.md</c> 2.1).</summary>
    public const int HeaderLogoMaxWidth = 25 * Unit;
}

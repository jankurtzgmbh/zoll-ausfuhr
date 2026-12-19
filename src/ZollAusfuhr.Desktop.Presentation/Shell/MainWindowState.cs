using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.Shell;

/// <summary>Everything the main window shows, as text. The form only lays it out.</summary>
public sealed record MainWindowState
{
    /// <summary>Gets the window title with the version.</summary>
    public required string WindowTitle { get; init; }

    /// <summary>Gets the name in the header: the tenant name, or the product name while no tenant is open.</summary>
    public required string HeaderTitle { get; init; }

    /// <summary>Gets the tenant the user works for, or <see langword="null"/> if none is open (no configuration folder). It brings the logo box of the header.</summary>
    public ActiveTenant? Tenant { get; init; }

    /// <summary>Gets the line below the tenant name: the code, and a rejected logo with symbol and words. Empty without a tenant.</summary>
    public string TenantSubtitle { get; init; } = string.Empty;

    /// <summary>Gets whether <see cref="TenantSubtitle"/> reports a problem with the logo.</summary>
    public bool TenantSubtitleIsProblem { get; init; }

    /// <summary>Gets the label of the button that switches to another tenant.</summary>
    public required string SwitchTenantText { get; init; }

    /// <summary>Gets the tooltip of that button, with its shortcut.</summary>
    public required string SwitchTenantToolTip { get; init; }

    /// <summary>Gets the heading of the empty state.</summary>
    public required string EmptyHeading { get; init; }

    /// <summary>Gets the sentence below the heading of the empty state: what to do next.</summary>
    public required string EmptyText { get; init; }

    /// <summary>Gets the text of the status bar: the configuration folder or what is wrong with it.</summary>
    public required string StatusText { get; init; }

    /// <summary>Gets the tooltip of the status bar: the whole status text and the technical details (option names), which stay out of the visible text.</summary>
    public required string StatusToolTip { get; init; }

    /// <summary>Gets whether <see cref="StatusText"/> reports a problem (shown with a symbol, not only in colour).</summary>
    public bool StatusIsProblem { get; init; }

    /// <summary>Gets the version in the status bar.</summary>
    public required string VersionText { get; init; }
}

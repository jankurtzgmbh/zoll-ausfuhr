namespace ZollAusfuhr.Desktop.Presentation.Shell;

/// <summary>Everything the main window shows, as text. The form only lays it out.</summary>
public sealed record MainWindowState
{
    /// <summary>Gets the window title with the version.</summary>
    public required string WindowTitle { get; init; }

    /// <summary>Gets the product name in the header. Until a tenant is chosen there is no logo and no tenant name.</summary>
    public required string HeaderTitle { get; init; }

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

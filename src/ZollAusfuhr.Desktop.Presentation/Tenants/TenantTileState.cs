namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>One tile of the tenant selection: logo, name, code and what is wrong with the tenant, if anything.</summary>
public sealed record TenantTileState
{
    /// <summary>Gets the tenant that a click on the tile opens. <see langword="null"/> if the tenant cannot be opened.</summary>
    public ActiveTenant? Tenant { get; init; }

    /// <summary>Gets the tenant code.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the name of the tenant, or the code if it has none.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Gets the line below the name that tells why the tile has a symbol: a rejected logo or an unreadable tenant. Empty if all is well.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>Gets whether <see cref="Note"/> is a problem (shown with a symbol).</summary>
    public bool HasProblem { get; init; }

    /// <summary>Gets the full reason behind <see cref="Note"/>, for the tooltip and for the message when the tenant is opened by its code. Empty if all is well.</summary>
    public string Detail { get; init; } = string.Empty;

    /// <summary>Gets the whole text for the tooltip: name, code and the full reason of the note.</summary>
    public required string ToolTip { get; init; }

    /// <summary>Gets the accessible name: name, code and note in one sentence.</summary>
    public required string AccessibleName { get; init; }

    /// <summary>Gets whether the tile can be chosen. A tenant whose file cannot be read stays visible but cannot be opened.</summary>
    public bool IsEnabled => Tenant is not null;

    /// <summary>Gets the logo of the tile, or <see langword="null"/> if the tenant has none or it was rejected.</summary>
    public LogoView? Logo => Tenant?.Logo;
}

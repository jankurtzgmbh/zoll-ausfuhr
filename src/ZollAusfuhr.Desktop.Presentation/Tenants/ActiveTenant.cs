namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>The tenant the user works for. Shown in the header of the main window: logo if there is one, name, code.</summary>
public sealed record ActiveTenant
{
    /// <summary>Gets the tenant code as written in the configuration.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the name shown next to the logo. The code if the tenant has no name.</summary>
    public required string DisplayName { get; init; }

    /// <summary>Gets the logo, or <see langword="null"/> if there is none or it was rejected (<see cref="LogoProblem"/>).</summary>
    public LogoView? Logo { get; init; }

    /// <summary>Gets why the logo is not shown, or <see langword="null"/> if it is fine or the tenant has none.</summary>
    public string? LogoProblem { get; init; }
}

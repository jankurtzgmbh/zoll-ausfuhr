namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Default contact person written into declarations.</summary>
public sealed record ContactSettings
{
    /// <summary>Gets the name of the contact person.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the phone number.</summary>
    public string Phone { get; init; } = string.Empty;

    /// <summary>Gets the e-mail address.</summary>
    public string Email { get; init; } = string.Empty;
}

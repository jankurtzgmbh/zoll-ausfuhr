namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Preference rule for one destination country.</summary>
/// <param name="Mode">The preference mode.</param>
/// <param name="Language">The statement language (<c>de</c> or <c>en</c>).</param>
public sealed record DestinationPreference(PreferenceMode Mode, string Language)
{
    /// <summary>
    /// Gets the statement text for this destination country, or <see langword="null"/> to use the tenant's
    /// text for <see cref="Mode"/> and <see cref="Language"/>. It is the default and can be changed per invoice.
    /// </summary>
    public string? Statement { get; init; }

    /// <summary>
    /// Gets what applies to this destination above the value limit of <see cref="PreferenceMode.WithoutAuthorisation"/>
    /// (<see cref="PreferenceMode.RegisteredExporter"/> or <see cref="PreferenceMode.MovementCertificate"/>), or <see langword="null"/> to use
    /// <see cref="PreferenceSettings.AboveThresholdMode"/> of the tenant. It depends on the agreement with the country; the United Kingdom,
    /// for example, has no movement certificate.
    /// </summary>
    public PreferenceMode? AboveThresholdMode { get; init; }
}

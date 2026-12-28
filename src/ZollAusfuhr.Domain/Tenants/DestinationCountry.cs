namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Export settings for one destination country.</summary>
public sealed record DestinationCountry
{
    /// <summary>Gets the ISO country code of the destination.</summary>
    public string Country { get; init; } = string.Empty;

    /// <summary>Gets the exit customs office.</summary>
    public string ExitCustomsOffice { get; init; } = string.Empty;

    /// <summary>Gets the transit countries in route order.</summary>
    public IReadOnlyList<string> Transit { get; init; } = [];

    /// <summary>Gets the inland mode of transport (customs code list, e.g. <c>3</c> for road). At the border road is always declared.</summary>
    public string TransportMode { get; init; } = string.Empty;

    /// <summary>Gets the preference rule, or <see langword="null"/> to use the tenant default.</summary>
    public DestinationPreference? Preference { get; init; }

    /// <summary>Gets a free remark for administrators.</summary>
    public string Remark { get; init; } = string.Empty;
}

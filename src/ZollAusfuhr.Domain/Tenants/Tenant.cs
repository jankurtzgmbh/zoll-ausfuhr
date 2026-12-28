using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>
/// A company that files export declarations with this application. Apart from <see cref="Id"/>,
/// settings may be incomplete while an administrator is editing them; <see cref="TenantValidator"/>
/// reports what is missing before the tenant can be used.
/// </summary>
public sealed record Tenant
{
    /// <summary>Initializes a new instance of the <see cref="Tenant"/> class.</summary>
    /// <param name="id">The tenant ID.</param>
    public Tenant(TenantId id)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
    }

    /// <summary>Gets the tenant ID (short code).</summary>
    public TenantId Id { get; }

    /// <summary>Gets the name shown in the window header.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Gets the legal name of the company.</summary>
    public string LegalName { get; init; } = string.Empty;

    /// <summary>Gets the file name of the optional logo, relative to the tenant folder.</summary>
    public string? Logo { get; init; }

    /// <summary>Gets texts expected in the tenant's invoices (warning if none is found).</summary>
    public IReadOnlyList<string> MarkerTexts { get; init; } = [];

    /// <summary>Gets the letterheads of the invoices of this tenant, one <see cref="LetterheadEntry"/> per line; a safety net like <see cref="MarkerTexts"/>.</summary>
    public IReadOnlyList<string> Letterheads { get; init; } = [];

    /// <summary>Gets the identifiers in the customs software.</summary>
    public CustomsSoftwareSettings CustomsSoftware { get; init; } = new();

    /// <summary>Gets the default contact person.</summary>
    public ContactSettings Contact { get; init; } = new();

    /// <summary>Gets the output folders and file naming.</summary>
    public StorageSettings Storage { get; init; } = new();

    /// <summary>Gets the goods locations.</summary>
    public IReadOnlyList<GoodsLocation> GoodsLocations { get; init; } = [];

    /// <summary>Gets the settings per destination country.</summary>
    public IReadOnlyList<DestinationCountry> DestinationCountries { get; init; } = [];

    /// <summary>Gets the presentation date rules.</summary>
    public PresentationSettings Presentation { get; init; } = new();

    /// <summary>Gets the preference defaults and statement texts.</summary>
    public PreferenceSettings Preference { get; init; } = new();

    /// <summary>Gets the IDs of the layout profiles used by this tenant.</summary>
    public IReadOnlyList<string> Layouts { get; init; } = [];

    /// <summary>Gets the tenant-specific business rules.</summary>
    public TenantRules Rules { get; init; } = new();
}

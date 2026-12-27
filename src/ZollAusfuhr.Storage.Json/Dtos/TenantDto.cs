namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>File format of tenants/&lt;ID&gt;/tenant.json (schema version 1).</summary>
internal sealed record TenantDto
{
    public int SchemaVersion { get; init; }

    public long Revision { get; init; }

    public string? Id { get; init; }

    public string? DisplayName { get; init; }

    public string? LegalName { get; init; }

    public string? Logo { get; init; }

    public List<string>? MarkerTexts { get; init; }

    public List<string>? Letterheads { get; init; }

    public CustomsSoftwareDto? CustomsSoftware { get; init; }

    public ContactDto? Contact { get; init; }

    public StorageDto? Storage { get; init; }

    public List<GoodsLocationDto>? GoodsLocations { get; init; }

    public List<DestinationCountryDto>? DestinationCountries { get; init; }

    public PresentationDto? Presentation { get; init; }

    public PreferenceDto? Preference { get; init; }

    public List<string>? Layouts { get; init; }

    public RulesDto? Rules { get; init; }
}

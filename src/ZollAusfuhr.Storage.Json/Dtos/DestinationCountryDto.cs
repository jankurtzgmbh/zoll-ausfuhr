namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record DestinationCountryDto
{
    public string? Country { get; init; }

    public string? ExitCustomsOffice { get; init; }

    public List<string>? Transit { get; init; }

    public string? TransportMode { get; init; }

    public DestinationPreferenceDto? Preference { get; init; }

    public string? Remark { get; init; }
}

using System.Text.Json.Serialization;

namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>Identifiers in the customs software; names follow the customs software's terms.</summary>
internal sealed record CustomsSoftwareDto
{
    [JsonPropertyName("firmenNr")]
    public string? CompanyNumber { get; init; }

    [JsonPropertyName("partnerNr")]
    public string? PartnerNumber { get; init; }

    [JsonPropertyName("kundenNr")]
    public string? CustomerNumber { get; init; }

    public string? Eori { get; init; }

    public string? Branch { get; init; }
}

namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>
/// Identifiers in the customs software. The import format calls them <c>firmenNr</c>, <c>partnerNr</c> and
/// <c>kundenNr</c>; the configuration file uses English names like every other setting.
/// </summary>
internal sealed record CustomsSoftwareDto
{
    public string? CompanyNumber { get; init; }

    public string? PartnerNumber { get; init; }

    public string? CustomerNumber { get; init; }

    public string? Eori { get; init; }

    public string? Branch { get; init; }
}

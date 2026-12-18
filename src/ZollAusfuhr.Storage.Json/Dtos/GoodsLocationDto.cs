namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record GoodsLocationDto
{
    public string? Name { get; init; }

    public string? Addition { get; init; }

    public string? Street { get; init; }

    public string? PostalCode { get; init; }

    public string? City { get; init; }

    public string? ExportCustomsOffice { get; init; }

    public bool IsDefault { get; init; }

    public string? HolidayRegion { get; init; }
}

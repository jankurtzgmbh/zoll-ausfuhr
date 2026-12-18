namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record LayoutAddressesDto
{
    public string? HeadingPattern { get; init; }

    public string? DeliveryColumnText { get; init; }

    public string? CountryLinePattern { get; init; }

    public int? MaxLines { get; init; }
}

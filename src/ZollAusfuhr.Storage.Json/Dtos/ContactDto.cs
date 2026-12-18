namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record ContactDto
{
    public string? Name { get; init; }

    public string? Phone { get; init; }

    public string? Email { get; init; }
}

namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record TimeWindowDto
{
    public string? From { get; init; }

    public string? To { get; init; }
}

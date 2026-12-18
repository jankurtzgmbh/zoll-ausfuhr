namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record LayoutStatementDto
{
    public string? StartPattern { get; init; }

    public int? MaxLines { get; init; }
}

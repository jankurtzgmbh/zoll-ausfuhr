using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record HeaderFieldDto
{
    public HeaderField? Field { get; init; }

    public string? Pattern { get; init; }
}

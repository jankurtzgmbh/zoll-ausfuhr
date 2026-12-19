using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record DestinationPreferenceDto
{
    public PreferenceMode? Mode { get; init; }

    public string? Language { get; init; }

    public string? Statement { get; init; }

    public PreferenceMode? AboveThresholdMode { get; init; }
}

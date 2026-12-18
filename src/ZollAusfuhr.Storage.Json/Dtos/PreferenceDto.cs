using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record PreferenceDto
{
    public PreferenceMode? DefaultMode { get; init; }

    public string? DefaultLanguage { get; init; }

    public decimal? ValueThresholdEur { get; init; }

    public PreferenceMode? AboveThresholdMode { get; init; }

    public Dictionary<string, string>? Statements { get; init; }
}

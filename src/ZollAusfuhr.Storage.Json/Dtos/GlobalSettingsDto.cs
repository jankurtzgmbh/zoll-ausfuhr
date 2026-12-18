namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>File format of global.json (schema version 1).</summary>
internal sealed record GlobalSettingsDto
{
    public int SchemaVersion { get; init; }

    public long Revision { get; init; }

    public List<string>? EuMemberStates { get; init; }

    public Dictionary<string, string>? CountryNames { get; init; }

    public Dictionary<string, string>? FederalStates { get; init; }

    public Dictionary<string, string>? CustomsOffices { get; init; }

    public Dictionary<string, string>? DeclarationConstants { get; init; }

    public LimitsDto? Limits { get; init; }
}

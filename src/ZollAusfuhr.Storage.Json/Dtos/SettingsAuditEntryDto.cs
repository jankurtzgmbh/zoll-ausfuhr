namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>One line of tenants/&lt;ID&gt;/data/settings-audit.jsonl.</summary>
internal sealed record SettingsAuditEntryDto
{
    public string? Timestamp { get; init; }

    public string? User { get; init; }

    public string? Machine { get; init; }

    public string? ApplicationVersion { get; init; }

    public long Revision { get; init; }

    public string? Action { get; init; }

    public string? Entry { get; init; }

    public string? Field { get; init; }

    public string? Old { get; init; }

    public string? New { get; init; }
}

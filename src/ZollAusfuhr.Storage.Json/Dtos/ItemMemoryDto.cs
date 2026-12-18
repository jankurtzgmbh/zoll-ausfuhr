namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>File format of tenants/&lt;ID&gt;/data/item-customs-data.json (schema version 1).</summary>
internal sealed record ItemMemoryDto
{
    public int SchemaVersion { get; init; }

    public long Revision { get; init; }

    public List<ItemMemoryEntryDto>? Items { get; init; }
}

internal sealed record ItemMemoryEntryDto
{
    public string? ItemNumber { get; init; }

    public string? HsCode { get; init; }

    public string? Origin { get; init; }

    public string? FederalStateOfOrigin { get; init; }

    public string? LearnedOn { get; init; }
}

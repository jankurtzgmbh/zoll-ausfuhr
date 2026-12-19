using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>File format of tenants/&lt;ID&gt;/layouts/&lt;name&gt;.layout.json (schema version 1).</summary>
internal sealed record LayoutProfileDto
{
    public int SchemaVersion { get; init; }

    public long Revision { get; init; }

    public string? Id { get; init; }

    public string? DisplayName { get; init; }

    public List<string>? Fingerprint { get; init; }

    public string? InvoiceStartPattern { get; init; }

    public List<HeaderFieldDto>? HeaderFields { get; init; }

    public string? DateFormat { get; init; }

    public DecimalSeparator? AmountSeparator { get; init; }

    public DecimalSeparator? ItemWeightSeparator { get; init; }

    public string? DefaultCurrency { get; init; }

    public LayoutAddressesDto? Addresses { get; init; }

    public LayoutItemTableDto? ItemTable { get; init; }

    public LayoutStatementDto? Statement { get; init; }

    public List<string>? IgnorePatterns { get; init; }
}

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>A place where goods are presented to customs.</summary>
public sealed record GoodsLocation
{
    /// <summary>Gets the short name shown in pick lists.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets an optional address addition (e.g. hall, gate).</summary>
    public string Addition { get; init; } = string.Empty;

    /// <summary>Gets the street and house number.</summary>
    public string Street { get; init; } = string.Empty;

    /// <summary>Gets the postal code.</summary>
    public string PostalCode { get; init; } = string.Empty;

    /// <summary>Gets the city.</summary>
    public string City { get; init; } = string.Empty;

    /// <summary>Gets the export customs office responsible for this location.</summary>
    public string ExportCustomsOffice { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether this location is proposed by default.</summary>
    public bool IsDefault { get; init; }

    /// <summary>Gets the ISO 3166-2 region whose public holidays apply (e.g. <c>DE-BW</c>).</summary>
    public string HolidayRegion { get; init; } = string.Empty;
}

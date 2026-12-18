using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Settings outside the layout profile that the extraction needs.</summary>
/// <param name="Global">The global settings; used to resolve country and federal state names.</param>
public sealed record ExtractionSettings(GlobalSettings Global)
{
    /// <summary>
    /// Gets the tenant's pattern for freight rows, matched against item number and description;
    /// empty means that the invoice has no freight rows.
    /// </summary>
    public string FreightItemPattern { get; init; } = string.Empty;

    /// <summary>Gets the currency used when an item row shows none.</summary>
    public string DefaultCurrency { get; init; } = "EUR";
}

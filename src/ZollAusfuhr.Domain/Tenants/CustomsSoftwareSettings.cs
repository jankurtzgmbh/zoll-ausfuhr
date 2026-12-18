namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Identifiers of the tenant in the customs software. Formats are checked by <see cref="TenantValidator"/>.</summary>
public sealed record CustomsSoftwareSettings
{
    /// <summary>Gets the company number (firmenNr) of the tenant in the customs software.</summary>
    public string CompanyNumber { get; init; } = string.Empty;

    /// <summary>Gets the participant number (partnerNr) of the data set header.</summary>
    public string PartnerNumber { get; init; } = string.Empty;

    /// <summary>Gets the customer number (kundenNr) of the data set header.</summary>
    public string CustomerNumber { get; init; } = string.Empty;

    /// <summary>Gets the EORI number of the declarant.</summary>
    public string Eori { get; init; } = string.Empty;

    /// <summary>Gets the branch number of the declarant.</summary>
    public string Branch { get; init; } = string.Empty;
}

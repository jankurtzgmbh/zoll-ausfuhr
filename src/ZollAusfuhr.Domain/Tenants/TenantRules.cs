namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Business rules that differ between tenants (specification 3.2 "Rules").</summary>
public sealed record TenantRules
{
    /// <summary>Gets the regular expression that identifies freight items by item number or description.</summary>
    public string FreightItemPattern { get; init; } = string.Empty;

    /// <summary>Gets the weight of one load carrier (pallet) in kilograms.</summary>
    public decimal LoadCarrierWeightKg { get; init; }

    /// <summary>Gets the package text written into the invoice; <c>{0}</c> is the number of packages.</summary>
    public string PackagesText { get; init; } = string.Empty;

    /// <summary>Gets the package text for repacked goods; <c>{0}</c> is the number of packages.</summary>
    public string PackagesTextRepacked { get; init; } = string.Empty;

    /// <summary>Gets HS code prefixes that require a quantity in the special unit.</summary>
    public IReadOnlyList<string> SpecialUnitHsPrefixes { get; init; } = [];

    /// <summary>Gets the federal state of origin proposed for German goods (01-16).</summary>
    public string DefaultFederalStateOfOrigin { get; init; } = string.Empty;

    /// <summary>Gets the Incoterm used when the invoice shows none.</summary>
    public string IncotermFallback { get; init; } = string.Empty;

    /// <summary>Gets the address block used as consignee by default.</summary>
    public ConsigneeSource DefaultConsignee { get; init; } = ConsigneeSource.DeliveryAddress;

    /// <summary>Gets how a PDF with several invoices is declared.</summary>
    public ShipmentDeclarationMode ShipmentDeclaration { get; init; } = ShipmentDeclarationMode.OneDeclaration;

    /// <summary>Gets the tolerance in euros when comparing values and sums.</summary>
    public decimal ValueToleranceEur { get; init; }

    /// <summary>Gets the tolerance in percent when comparing weights and sums.</summary>
    public decimal WeightTolerancePercent { get; init; }
}

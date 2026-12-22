using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>
/// The parts of the settings that can be edited. Everything else of the tenant is saved as it was loaded, so nothing can change that the audit
/// does not name.
/// </summary>
/// <param name="GoodsLocations">The goods locations as edited.</param>
/// <param name="DestinationCountries">The destination countries as edited.</param>
public sealed record TenantSettingsEdit(
    IReadOnlyList<GoodsLocation> GoodsLocations, IReadOnlyList<DestinationCountry> DestinationCountries);

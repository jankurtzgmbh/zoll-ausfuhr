using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>The settings of a tenant as read for editing.</summary>
/// <param name="Tenant">The tenant as stored.</param>
/// <param name="Revision">The revision read; saving fails if the stored one is another by then.</param>
/// <param name="Global">The global settings the tenant is checked against.</param>
public sealed record LoadedTenantSettings(Tenant Tenant, long Revision, GlobalSettings Global);

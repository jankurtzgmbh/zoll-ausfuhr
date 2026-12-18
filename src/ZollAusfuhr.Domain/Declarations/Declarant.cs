using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>The company that files the declaration, as the customs software knows it (copied from the tenant).</summary>
/// <param name="Tenant">The tenant ID.</param>
/// <param name="Customs">The identifiers in the customs software.</param>
/// <param name="Contact">The contact person written into the declaration.</param>
public sealed record Declarant(TenantId Tenant, CustomsSoftwareSettings Customs, ContactSettings Contact);

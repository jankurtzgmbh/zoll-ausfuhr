namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>The result of opening one tenant by its code (<c>--tenant</c>): the tenant, or the German text that says why it cannot be opened.</summary>
/// <param name="Tenant">The tenant, or <see langword="null"/> if it cannot be opened.</param>
/// <param name="Problem">Why not, or <see langword="null"/> if it was opened.</param>
public sealed record TenantOpening(ActiveTenant? Tenant, string? Problem);

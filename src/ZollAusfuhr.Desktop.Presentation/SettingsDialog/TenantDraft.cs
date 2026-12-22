using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The single values of the tenant as edited; the tabs without a list share it.</summary>
/// <param name="tenant">The tenant as loaded.</param>
internal sealed class TenantDraft(Tenant tenant)
{
    public Tenant Value { get; set; } = tenant;
}

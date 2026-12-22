using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>What saving an edit would do.</summary>
/// <param name="Tenant">The tenant as it would be stored (canonical form).</param>
/// <param name="Issues">All issues of that tenant.</param>
/// <param name="Blocking">The errors that prevent saving. Every setting with an error rule can be edited, so every error blocks.</param>
/// <param name="Changes">The values that would change in the file, including codes that are only put into canonical form.</param>
/// <param name="IsEdited">Whether the user changed anything (canonical form alone is no edit).</param>
public sealed record TenantSettingsReview(
    Tenant Tenant,
    IReadOnlyList<ValidationIssue> Issues,
    IReadOnlyList<ValidationIssue> Blocking,
    IReadOnlyList<SettingsChange> Changes,
    bool IsEdited);

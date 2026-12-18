using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>Result of checking one tenant.</summary>
/// <param name="Id">The tenant ID.</param>
/// <param name="DisplayName">The display name, or empty if the tenant could not be loaded.</param>
/// <param name="LoadError">Why the tenant could not be loaded, or <see langword="null"/>.</param>
/// <param name="Issues">The validation issues of a loaded tenant.</param>
public sealed record TenantReport(
    TenantId Id, string DisplayName, OperationError? LoadError, IReadOnlyList<ValidationIssue> Issues)
{
    /// <summary>Gets a value indicating whether the tenant can be used (loaded and free of errors).</summary>
    public bool IsUsable => LoadError is null && Issues.All(i => i.Severity != Severity.Error);
}

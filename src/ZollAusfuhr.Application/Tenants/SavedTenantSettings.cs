using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>The result of saving settings.</summary>
/// <param name="Settings">The settings as stored now, with their new revision, to go on editing.</param>
/// <param name="AuditError">Why the audit could not be written although the settings are saved, or <see langword="null"/>.</param>
public sealed record SavedTenantSettings(LoadedTenantSettings Settings, OperationError? AuditError);

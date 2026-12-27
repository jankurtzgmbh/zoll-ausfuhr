using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>The result of saving settings.</summary>
/// <param name="Settings">The settings as stored now, with their new revision, to go on editing.</param>
/// <param name="AuditError">Why the audit could not be written although the settings are saved, or <see langword="null"/>.</param>
public sealed record SavedTenantSettings(LoadedTenantSettings Settings, OperationError? AuditError)
{
    /// <summary>Gets whether the folder of the declaration files does not exist or cannot be reached; every export stops until it is there.</summary>
    public bool ImportFolderMissing { get; init; }
}

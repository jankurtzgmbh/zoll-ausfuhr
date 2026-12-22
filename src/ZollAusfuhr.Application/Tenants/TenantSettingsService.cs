using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>
/// Use cases of the settings dialog: load the settings as a draft (ADR 0006), check an edit, save it if nobody else saved meanwhile, and write
/// every changed value to the audit.
/// </summary>
/// <param name="tenants">The tenant repository.</param>
/// <param name="globalSettings">The global settings repository.</param>
/// <param name="audit">The audit of settings changes.</param>
/// <param name="context">Who changes the settings, and with which program.</param>
/// <param name="time">The clock.</param>
public sealed class TenantSettingsService(
    ITenantRepository tenants, IGlobalSettingsRepository globalSettings, ISettingsAuditLog audit, ExportLogContext context, TimeProvider time)
{
    /// <summary>Loads the settings of a tenant for editing.</summary>
    /// <param name="id">The tenant ID.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The settings, or why they cannot be read.</returns>
    public async Task<Result<LoadedTenantSettings>> LoadAsync(TenantId id, CancellationToken cancellationToken)
    {
        var global = await globalSettings.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (!global.IsSuccess)
        {
            return global.Error!;
        }

        var tenant = await tenants.LoadAsync(id, cancellationToken).ConfigureAwait(false);
        return tenant.IsSuccess
            ? new LoadedTenantSettings(tenant.Value.Value, tenant.Value.Revision, global.Value.Value)
            : tenant.Error!;
    }

    /// <summary>Checks an edit without saving it.</summary>
    /// <param name="loaded">The settings as loaded.</param>
    /// <param name="edit">The edit.</param>
    /// <returns>The tenant as it would be stored, its issues and the changes.</returns>
    public static TenantSettingsReview Review(LoadedTenantSettings loaded, TenantSettingsEdit edit)
    {
        ArgumentNullException.ThrowIfNull(loaded);
        ArgumentNullException.ThrowIfNull(edit);
        var tenant = TenantCanonicalForm.Of(
            loaded.Tenant with { GoodsLocations = edit.GoodsLocations, DestinationCountries = edit.DestinationCountries });
        var issues = TenantValidator.Validate(tenant, loaded.Global);
        var known = TenantValidator.Validate(loaded.Tenant, loaded.Global).Select(Identity).ToHashSet(StringComparer.Ordinal);
        return new TenantSettingsReview(
            tenant,
            issues,
            [.. issues.Where(issue => issue.Severity == Severity.Error && (IsEditable(issue) || !known.Contains(Identity(issue))))],
            SettingsComparer.Compare(loaded.Tenant, tenant),
            SettingsComparer.Compare(TenantCanonicalForm.Of(loaded.Tenant), tenant).Count > 0);
    }

    /// <summary>Saves an edit and writes its changes to the audit.</summary>
    /// <param name="loaded">The settings as loaded.</param>
    /// <param name="edit">The edit.</param>
    /// <param name="cancellationToken">Cancels the operation before anything is written.</param>
    /// <returns>The stored settings, or an error: <see cref="ErrorKind.Conflict"/> if somebody else saved meanwhile,
    /// <see cref="ErrorKind.Invalid"/> if the edit has errors, or the failure of writing. With an error nothing was changed.</returns>
    public async Task<Result<SavedTenantSettings>> SaveAsync(
        LoadedTenantSettings loaded, TenantSettingsEdit edit, CancellationToken cancellationToken)
    {
        var review = Review(loaded, edit);
        if (review.Blocking.Count > 0)
        {
            return OperationError.Create(ErrorKind.Invalid, SettingsMessageKeys.NotValid, review.Blocking.Count);
        }

        if (review.Changes.Count == 0)
        {
            return new SavedTenantSettings(loaded, null);
        }

        // Checked first: settings that everybody may change (decision F11) must not change without a trace.
        var id = loaded.Tenant.Id;
        var writable = await audit.CheckWritableAsync(id, cancellationToken).ConfigureAwait(false);
        if (!writable.IsSuccess)
        {
            return writable.Error!;
        }

        var saved = await tenants.SaveAsync(review.Tenant, loaded.Revision, cancellationToken).ConfigureAwait(false);
        if (!saved.IsSuccess)
        {
            return saved.Error!;
        }

        var now = time.GetLocalNow();
        var entries = review.Changes
            .Select(change => new SettingsAuditEntry(now, context.User, context.Machine, context.ApplicationVersion, saved.Value, change))
            .ToList();

        // The settings are stored: from here on nothing cancels the audit any more.
        var logged = await audit.AppendAsync(id, entries, CancellationToken.None).ConfigureAwait(false);
        return new SavedTenantSettings(loaded with { Tenant = review.Tenant, Revision = saved.Value }, logged.Error);
    }

    private static bool IsEditable(ValidationIssue issue) =>
        issue.Field.StartsWith(SettingsComparer.GoodsLocations, StringComparison.Ordinal)
        || issue.Field.StartsWith(SettingsComparer.DestinationCountries, StringComparison.Ordinal);

    private static string Identity(ValidationIssue issue) => $"{issue.Code}|{issue.Field}|{string.Join('|', issue.Arguments)}";
}

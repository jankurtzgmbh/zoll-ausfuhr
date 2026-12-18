using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>Use cases for listing and validating tenants.</summary>
/// <param name="tenants">The tenant repository.</param>
/// <param name="globalSettings">The global settings repository.</param>
public sealed class TenantService(ITenantRepository tenants, IGlobalSettingsRepository globalSettings)
{
    /// <summary>Loads and validates the global settings.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The settings and their issues, or a load error.</returns>
    public async Task<Result<(GlobalSettings Settings, IReadOnlyList<ValidationIssue> Issues)>> LoadGlobalSettingsAsync(
        CancellationToken cancellationToken)
    {
        var loaded = await globalSettings.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return loaded.Error!;
        }

        IReadOnlyList<ValidationIssue> issues =
            [.. loaded.Value.StorageIssues, .. GlobalSettingsValidator.Validate(loaded.Value.Value)];
        return (loaded.Value.Value, issues);
    }

    /// <summary>Validates all tenants (or one) against the global settings.</summary>
    /// <param name="only">The tenant to validate, or <see langword="null"/> for all tenants.</param>
    /// <param name="global">The global settings.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>One report per tenant, or an error if the tenants cannot be listed.</returns>
    public async Task<Result<IReadOnlyList<TenantReport>>> ValidateAsync(
        TenantId? only, GlobalSettings global, CancellationToken cancellationToken)
    {
        IReadOnlyList<TenantId> ids;
        if (only is not null)
        {
            ids = [only];
        }
        else
        {
            var listed = await tenants.ListAsync(cancellationToken).ConfigureAwait(false);
            if (!listed.IsSuccess)
            {
                return listed.Error!;
            }

            ids = listed.Value;
        }

        var reports = new List<TenantReport>();
        foreach (var id in ids)
        {
            reports.Add(await ValidateOneAsync(id, global, cancellationToken).ConfigureAwait(false));
        }

        return reports;
    }

    private async Task<TenantReport> ValidateOneAsync(TenantId id, GlobalSettings global, CancellationToken cancellationToken)
    {
        var loaded = await tenants.LoadAsync(id, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return new TenantReport(id, string.Empty, loaded.Error, []);
        }

        var tenant = loaded.Value.Value;
        IReadOnlyList<ValidationIssue> issues = [.. loaded.Value.StorageIssues, .. TenantValidator.Validate(tenant, global)];
        return new TenantReport(id, tenant.DisplayName, null, issues);
    }
}

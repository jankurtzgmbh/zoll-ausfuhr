using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Reads the invoices of a document with the settings and layout profiles of a tenant.</summary>
/// <param name="tenants">The tenant settings.</param>
/// <param name="globalSettings">The global settings.</param>
/// <param name="layouts">The layout profiles.</param>
/// <param name="reader">Reads the text of the document.</param>
public sealed class InvoiceReadService(
    ITenantRepository tenants,
    IGlobalSettingsRepository globalSettings,
    ILayoutProfileRepository layouts,
    IDocumentTextReader reader)
{
    /// <summary>
    /// Reads a document. The first layout profile of the tenant whose fingerprint occurs in the document is used.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The invoices, or an error if settings, document or layout cannot be used.</returns>
    public async Task<Result<InvoiceReadResult>> ReadAsync(TenantId tenantId, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(path);
        var global = await globalSettings.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (!global.IsSuccess)
        {
            return global.Error!;
        }

        var tenant = await tenants.LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!tenant.IsSuccess)
        {
            return tenant.Error!;
        }

        var text = await reader.ReadAsync(path, cancellationToken).ConfigureAwait(false);
        if (!text.IsSuccess)
        {
            return text.Error!;
        }

        var profile = await FindProfileAsync(tenant.Value.Value, text.Value, cancellationToken).ConfigureAwait(false);
        if (!profile.IsSuccess)
        {
            return profile.Error!;
        }

        var settings = SettingsFor(tenant.Value.Value, global.Value.Value);
        var document = InvoiceExtractor.Extract(text.Value, profile.Value, settings);
        return document.IsSuccess
            ? new InvoiceReadResult(profile.Value.Id, document.Value, tenant.Value.Value, global.Value.Value) { Profile = profile.Value, Text = text.Value }
            : document.Error!;
    }

    /// <summary>Returns the settings with which a document of a tenant is read; reading a corrected file again must use the same.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="global">The global settings.</param>
    /// <returns>The settings of the extraction.</returns>
    public static ExtractionSettings SettingsFor(Tenant tenant, Domain.Configuration.GlobalSettings global)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(global);
        return new ExtractionSettings(global) { FreightItemPattern = tenant.Rules.FreightItemPattern };
    }

    private async Task<Result<LayoutProfile>> FindProfileAsync(Tenant tenant, DocumentText text, CancellationToken cancellationToken)
    {
        foreach (var name in tenant.Layouts)
        {
            var id = LayoutProfileId.TryCreate(name);
            if (!id.IsSuccess)
            {
                return id.Error!;
            }

            var loaded = await layouts.LoadAsync(tenant.Id, id.Value, cancellationToken).ConfigureAwait(false);
            if (!loaded.IsSuccess)
            {
                return loaded.Error!;
            }

            var profile = loaded.Value.Value;
            if (LayoutProfileValidator.Validate(profile).Any(issue => issue.Severity == Severity.Error))
            {
                return OperationError.Create(ErrorKind.Invalid, ExtractionMessageKeys.LayoutInvalid, profile.Id.Value);
            }

            if (LayoutFingerprint.Matches(text, profile))
            {
                return profile;
            }
        }

        return OperationError.Create(ErrorKind.NotFound, ExtractionMessageKeys.NoLayoutMatches, tenant.Id.Value);
    }
}

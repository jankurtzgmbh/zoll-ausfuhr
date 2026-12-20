using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>Proposes and checks the presentation date with <see cref="PresentationDateService"/>, the rules the export itself applies.</summary>
public sealed class PresentationDates(ITenantRepository tenants, PresentationDateService service, MessageCatalog messages) : IPresentationDates
{
    /// <inheritdoc/>
    public async Task<PresentationProposal> ProposeAsync(string tenantId, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (loaded.Error is { } error)
        {
            return new PresentationProposal(null, string.Empty, error);
        }

        var (tenant, location) = (loaded.Tenant!, loaded.Location!);
        var window = DesktopText.Format("Export_Window", tenant.Presentation.TimeWindowFrom, tenant.Presentation.TimeWindowTo);
        var proposed = service.Propose(tenant, location);
        return proposed.IsSuccess
            ? new PresentationProposal(proposed.Value, window, string.Empty)
            : new PresentationProposal(null, window, messages.Format(proposed.Error!));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<PresentationFinding>> CheckAsync(string tenantId, DateOnly day, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (loaded.Error is { } error)
        {
            return [new PresentationFinding(true, error)];
        }

        var (tenant, location) = (loaded.Tenant!, loaded.Location!);
        var checkedDate = service.Validate(day, tenant, location);
        if (!checkedDate.IsSuccess)
        {
            return [new PresentationFinding(true, messages.Format(checkedDate.Error!))];
        }

        return
        [
            .. checkedDate.Value
                .Where(issue => issue.Severity != Severity.Info)
                .Select(issue => new PresentationFinding(
                    issue.Severity == Severity.Error,
                    DesktopText.Format(
                        "Export_DateFinding",
                        InvoiceDetailsBuilder.Symbol(issue.Severity == Severity.Error ? FindingLevel.Error : FindingLevel.Warning),
                        InvoiceDetailsBuilder.Word(issue.Severity == Severity.Error ? FindingLevel.Error : FindingLevel.Warning),
                        issue.Code,
                        messages.Format(issue)))),
        ];
    }

    private sealed record Loaded(Domain.Tenants.Tenant? Tenant, Domain.Tenants.GoodsLocation? Location, string? Error);

    private async Task<Loaded> LoadAsync(string tenantId, CancellationToken cancellationToken)
    {
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new Loaded(null, null, messages.Format(id.Error!));
        }

        var loaded = await tenants.LoadAsync(id.Value, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return new Loaded(null, null, messages.Format(loaded.Error!));
        }

        var tenant = loaded.Value.Value;
        var location = new ExportInput().SelectLocation(tenant);
        return location is null
            ? new Loaded(null, null, DesktopText.Get("Export_NoGoodsLocation"))
            : new Loaded(tenant, location, null);
    }
}

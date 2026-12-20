using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Recreates the declaration of an invoice with the inputs that were entered for an earlier export (read from the file of the
/// previous solution), so that both files can be compared. Nothing is written. Not recoverable from a file: whether the goods
/// were repacked, the load carriers, freight, net masses typed in and the rate day; the user can document them in a companion
/// file (<see cref="ReplayManualInputs"/>).
/// </summary>
/// <param name="tenants">Gives the goods locations of the tenant.</param>
/// <param name="export">Puts the declarations together.</param>
public sealed class DeclarationReplayService(ITenantRepository tenants, DeclarationExportService export)
{
    /// <summary>Recreates one declaration.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the invoice document.</param>
    /// <param name="request">The inputs of the earlier export.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The declaration with the findings; without a file if the declaration is blocked by findings.</returns>
    public async Task<Result<ReplayOutcome>> ReplayAsync(TenantId tenantId, string path, ReplayRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(request);
        var tenant = await tenants.LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!tenant.IsSuccess)
        {
            return tenant.Error!;
        }

        var location = FindLocation(tenant.Value.Value, request);
        if (location is null)
        {
            var address = $"{request.GoodsLocationStreet}, {request.GoodsLocationPostalCode} {request.GoodsLocationCity}";
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.ReplayLocationUnknown, address);
        }

        var manual = request.Manual;
        var input = new ExportInput
        {
            PresentationDate = request.PresentationDate,
            CheckPresentationDate = false,
            CheckExportLog = false,
            AcceptWarnings = true,
            Packages = manual?.Packages ?? request.Packages,
            GoodsLocation = location.Name,
            Freight = manual?.Freight,
            LoadCarriers = manual?.LoadCarriers,
            RateDay = manual?.RateDay,
            Repacked = manual?.Repacked ?? false,
            ItemNetMasses = manual?.ItemNetMasses ?? [],

            // The old file is one declaration: if the tenant declares every invoice of the document on its own, only the declaration
            // of this file is put together, and the packages read from the file belong to it.
            OnlyDeclaration = request.Reference,
        };
        var prepared = await export.PrepareAsync(tenantId, path, input, cancellationToken).ConfigureAwait(false);
        if (!prepared.IsSuccess)
        {
            return prepared.Error!;
        }

        var preparation = prepared.Value;
        if (preparation.Files.Count == 0)
        {
            return new ReplayOutcome(preparation, null);
        }

        var file = preparation.Files.FirstOrDefault(candidate => string.Equals(candidate.Reference, request.Reference, StringComparison.Ordinal));
        return file is null
            ? OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.ReplayReferenceNotFound, request.Reference)
            : new ReplayOutcome(preparation, file);
    }

    private static GoodsLocation? FindLocation(Tenant tenant, ReplayRequest request) =>
        tenant.GoodsLocations.FirstOrDefault(location =>
            Same(location.Street, request.GoodsLocationStreet)
            && Same(location.PostalCode, request.GoodsLocationPostalCode)
            && Same(location.City, request.GoodsLocationCity));

    private static bool Same(string left, string right) =>
        string.Equals(Normalise(left), Normalise(right), StringComparison.OrdinalIgnoreCase);

    private static string Normalise(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}

/// <summary>The result of a replay.</summary>
/// <param name="Preparation">The check, the findings and all files that the document yields.</param>
/// <param name="File">The file of the declaration with the requested reference; <see langword="null"/> if the declaration is blocked by findings.</param>
public sealed record ReplayOutcome(DeclarationPreparation Preparation, SerializedDeclaration? File);

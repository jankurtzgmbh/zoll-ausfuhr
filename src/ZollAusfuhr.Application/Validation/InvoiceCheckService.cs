using ZollAusfuhr.Application.Currency;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Currency;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Validation;

/// <summary>Reads a document and validates its invoices with the rules of the tenant.</summary>
/// <param name="reader">Reads the invoices of the document.</param>
/// <param name="itemMemory">Gives the commodity codes and origins remembered for the tenant.</param>
/// <param name="conversion">Obtains the customs exchange rates for invoices in a foreign currency; without it such invoices are reported as lacking a rate.</param>
public sealed class InvoiceCheckService(InvoiceReadService reader, IItemMemoryRepository itemMemory, CurrencyConversionService? conversion = null)
{
    /// <summary>Reads and validates a document.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The invoices with their findings and statuses, or the error of reading the document.</returns>
    public Task<Result<InvoiceCheckReport>> CheckAsync(TenantId tenantId, string path, CancellationToken cancellationToken) =>
        CheckAsync(tenantId, path, ManualEntries.None, cancellationToken);

    /// <summary>Reads and validates a document, taking the data the user gives by hand into account.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="manual">Data the user gives by hand; what they cover is not reported as missing.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The invoices with their findings and statuses, or the error of reading the document.</returns>
    public Task<Result<InvoiceCheckReport>> CheckAsync(TenantId tenantId, string path, ManualEntries manual, CancellationToken cancellationToken) =>
        CheckAsync(tenantId, path, manual, (DateOnly?)null, cancellationToken);

    /// <summary>Reads and validates a document; invoices in a foreign currency are converted with the customs exchange rate of a day.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="manual">Data the user gives by hand; what they cover is not reported as missing.</param>
    /// <param name="rateDay">The day whose rate applies; <see langword="null"/> takes today.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The invoices with their findings and statuses, or the error of reading the document.</returns>
    public Task<Result<InvoiceCheckReport>> CheckAsync(
        TenantId tenantId, string path, ManualEntries manual, DateOnly? rateDay, CancellationToken cancellationToken) =>
        CheckAsync(tenantId, path, manual, _ => rateDay, cancellationToken);

    /// <summary>Reads and validates a document; the day whose customs exchange rate applies is chosen once the tenant is known (for example from its presentation date).</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="path">The path of the document.</param>
    /// <param name="manual">Data the user gives by hand; what they cover is not reported as missing.</param>
    /// <param name="rateDay">Gives the day whose rate applies for the tenant; <see langword="null"/> takes today.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The invoices with their findings and statuses, or the error of reading the document.</returns>
    public async Task<Result<InvoiceCheckReport>> CheckAsync(
        TenantId tenantId, string path, ManualEntries manual, Func<Domain.Tenants.Tenant, DateOnly?> rateDay, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(manual);
        ArgumentNullException.ThrowIfNull(rateDay);
        var read = await reader.ReadAsync(tenantId, path, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return read.Error!;
        }

        var memory = await itemMemory.LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!memory.IsSuccess)
        {
            return memory.Error!;
        }

        // Freight and net masses given by hand are put on the invoice first, so that the check and the declaration see it like a printed freight line.
        var document = ManualItemNetMass.Apply(
            ManualFreight.Apply(read.Value.Document, manual, read.Value.Tenant.Rules.ShipmentDeclaration), manual);
        var withFreight = read.Value with { Document = document };
        var currencies = document.Invoices.SelectMany(extracted => CurrencyConversionService.CurrenciesOf(extracted.Invoice));
        var converter = conversion is null
            ? EuroConverter.EuroOnly
            : await conversion.PrepareAsync(currencies, rateDay(read.Value.Tenant), cancellationToken).ConfigureAwait(false);
        var check = InvoiceValidator.Validate(document, read.Value.Tenant, read.Value.Global, memory.Value.Value, manual, converter);
        return new InvoiceCheckReport(withFreight, check) { Converter = converter };
    }
}

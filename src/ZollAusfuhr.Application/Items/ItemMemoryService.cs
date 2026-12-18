using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Items;

/// <summary>Shows and changes the item memory of a tenant.</summary>
/// <param name="repository">Stores the memory.</param>
/// <param name="tenants">Makes sure the tenant exists before its memory is shown or changed.</param>
/// <param name="timeProvider">Gives today's date for new entries (Europe/Berlin).</param>
public sealed class ItemMemoryService(IItemMemoryRepository repository, ITenantRepository tenants, TimeProvider timeProvider)
{
    private static readonly Lazy<TimeZoneInfo> GermanTimeZone = new(() => TimeZoneInfo.FindSystemTimeZoneById(PresentationDateService.TimeZoneId));

    /// <summary>Lists the remembered items of a tenant.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The entries ordered by item number, or the error of loading.</returns>
    public async Task<Result<IReadOnlyList<ItemMemoryEntry>>> ListAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var known = await tenants.LoadAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (!known.IsSuccess)
        {
            return known.Error!;
        }

        var loaded = await repository.LoadAsync(tenant, cancellationToken).ConfigureAwait(false);
        return loaded.IsSuccess ? loaded.Value.Value.Entries.ToList() : loaded.Error!;
    }

    /// <summary>Stores the customs data of one item by hand; replaces what was remembered.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="itemNumber">The item number.</param>
    /// <param name="hsCode">The commodity code.</param>
    /// <param name="origin">The country of origin.</param>
    /// <param name="federalState">The federal state of origin, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Success, or the error of loading, saving or an invalid item number.</returns>
    public Task<Result> SetAsync(
        TenantId tenant,
        string itemNumber,
        HsCode hsCode,
        CountryCode origin,
        FederalStateCode? federalState,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(itemNumber);
        ArgumentNullException.ThrowIfNull(hsCode);
        ArgumentNullException.ThrowIfNull(origin);
        var entry = new ItemMemoryEntry
        {
            ItemNumber = itemNumber,
            HsCode = hsCode,
            Origin = origin,
            FederalStateOfOrigin = federalState,
            LearnedOn = Today(),
        };
        return UpdateAsync(tenant, memory => memory.Remember(entry), cancellationToken);
    }

    /// <summary>Removes one item from the memory.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="itemNumber">The item number.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Success, or an error if nothing was remembered for the item number or saving failed.</returns>
    public Task<Result> ForgetAsync(TenantId tenant, string itemNumber, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(itemNumber);
        return UpdateAsync(
            tenant,
            memory => Forget(memory, itemNumber),
            cancellationToken);
    }

    /// <summary>Remembers the items of a checked document and saves the memory if something changed.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="report">The document as read and validated.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>What changed, or the error of loading or saving.</returns>
    public async Task<Result<LearnResult>> LearnAsync(TenantId tenant, InvoiceCheckReport report, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(report);
        var loaded = await repository.LoadAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return loaded.Error!;
        }

        var learned = ItemLearning.Learn(loaded.Value.Value, report.Read.Document, report.Check, Today());
        if (!learned.IsSuccess)
        {
            return learned.Error!;
        }

        var (memory, result) = learned.Value;
        if (!result.Changed)
        {
            return result;
        }

        var saved = await repository.SaveAsync(tenant, memory, loaded.Value.Revision, cancellationToken).ConfigureAwait(false);
        return saved.IsSuccess ? result : saved.Error!;
    }

    private static Result<ItemMemory> Forget(ItemMemory memory, string itemNumber)
    {
        var next = memory.Forget(itemNumber);
        return next is null
            ? OperationError.Create(ErrorKind.NotFound, ItemMemoryMessageKeys.NotRemembered, itemNumber)
            : next;
    }

    private async Task<Result> UpdateAsync(TenantId tenant, Func<ItemMemory, Result<ItemMemory>> change, CancellationToken cancellationToken)
    {
        var known = await tenants.LoadAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (!known.IsSuccess)
        {
            return known.Error!;
        }

        var loaded = await repository.LoadAsync(tenant, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return loaded.Error!;
        }

        var changed = change(loaded.Value.Value);
        if (!changed.IsSuccess)
        {
            return changed.Error!;
        }

        var saved = await repository.SaveAsync(tenant, changed.Value, loaded.Value.Revision, cancellationToken).ConfigureAwait(false);
        return saved.IsSuccess ? Result.Success : saved.Error!;
    }

    private DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), GermanTimeZone.Value).DateTime);
}

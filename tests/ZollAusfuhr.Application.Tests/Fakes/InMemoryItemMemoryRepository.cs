using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tests.Fakes;

internal sealed class InMemoryItemMemoryRepository : IItemMemoryRepository
{
    public Dictionary<TenantId, (ItemMemory Memory, long Revision)> Stored { get; } = [];

    public int SaveCount { get; private set; }

    public Task<Result<StoredDocument<ItemMemory>>> LoadAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        var (memory, revision) = Stored.TryGetValue(tenant, out var found) ? found : (ItemMemory.Empty, 0L);
        Result<StoredDocument<ItemMemory>> result = new StoredDocument<ItemMemory>(memory, revision, []);
        return Task.FromResult(result);
    }

    public Task<Result<long>> SaveAsync(TenantId tenant, ItemMemory memory, long expectedRevision, CancellationToken cancellationToken)
    {
        var current = Stored.TryGetValue(tenant, out var found) ? found.Revision : 0L;
        if (current != expectedRevision)
        {
            Result<long> conflict = OperationError.Create(ErrorKind.Conflict, StorageMessageKeys.Conflict, "item memory", expectedRevision, current);
            return Task.FromResult(conflict);
        }

        SaveCount++;
        Stored[tenant] = (memory, current + 1);
        Result<long> saved = current + 1;
        return Task.FromResult(saved);
    }
}

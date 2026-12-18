using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Reads and writes the item memory of a tenant.</summary>
public interface IItemMemoryRepository
{
    /// <summary>Loads the item memory of a tenant.</summary>
    /// <param name="tenant">The tenant ID.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The memory with its revision; an empty memory with revision 0 if nothing was stored yet, or an error.</returns>
    Task<Result<StoredDocument<ItemMemory>>> LoadAsync(TenantId tenant, CancellationToken cancellationToken);

    /// <summary>Saves the item memory of a tenant if nobody changed it since it was read.</summary>
    /// <param name="tenant">The tenant ID.</param>
    /// <param name="memory">The memory to store.</param>
    /// <param name="expectedRevision">The revision read before editing; 0 if nothing was stored yet.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new revision, or a <see cref="ErrorKind.Conflict"/> error.</returns>
    Task<Result<long>> SaveAsync(TenantId tenant, ItemMemory memory, long expectedRevision, CancellationToken cancellationToken);
}

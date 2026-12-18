using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Reads and writes tenant settings.</summary>
public interface ITenantRepository
{
    /// <summary>Lists the IDs of all stored tenants, ordered by ID.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The tenant IDs.</returns>
    Task<Result<IReadOnlyList<TenantId>>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Loads the settings of a tenant.</summary>
    /// <param name="id">The tenant ID.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The tenant with its revision, or an error (not found, invalid, unsupported version, …).</returns>
    Task<Result<StoredDocument<Tenant>>> LoadAsync(TenantId id, CancellationToken cancellationToken);

    /// <summary>Saves the settings of a tenant if nobody changed them since they were read.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="expectedRevision">The revision read before editing; 0 for a new tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new revision, or a <see cref="ErrorKind.Conflict"/> error.</returns>
    Task<Result<long>> SaveAsync(Tenant tenant, long expectedRevision, CancellationToken cancellationToken);
}

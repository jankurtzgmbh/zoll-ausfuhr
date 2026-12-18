using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Reads and writes the layout profiles of a tenant.</summary>
public interface ILayoutProfileRepository
{
    /// <summary>Lists the IDs of all stored profiles of a tenant, ordered by ID.</summary>
    /// <param name="tenant">The tenant ID.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The profile IDs.</returns>
    Task<Result<IReadOnlyList<LayoutProfileId>>> ListAsync(TenantId tenant, CancellationToken cancellationToken);

    /// <summary>Loads a profile.</summary>
    /// <param name="tenant">The tenant ID.</param>
    /// <param name="id">The profile ID.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The profile with its revision, or an error (not found, invalid, unsupported version, …).</returns>
    Task<Result<StoredDocument<LayoutProfile>>> LoadAsync(TenantId tenant, LayoutProfileId id, CancellationToken cancellationToken);

    /// <summary>Saves a profile if nobody changed it since it was read.</summary>
    /// <param name="tenant">The tenant ID.</param>
    /// <param name="profile">The profile.</param>
    /// <param name="expectedRevision">The revision read before editing; 0 for a new profile.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new revision, or a <see cref="ErrorKind.Conflict"/> error.</returns>
    Task<Result<long>> SaveAsync(TenantId tenant, LayoutProfile profile, long expectedRevision, CancellationToken cancellationToken);
}

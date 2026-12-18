using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Reads and writes the global settings shared by all tenants.</summary>
public interface IGlobalSettingsRepository
{
    /// <summary>Loads the global settings.</summary>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The settings with their revision, or an error.</returns>
    Task<Result<StoredDocument<GlobalSettings>>> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Saves the global settings if nobody changed them since they were read.</summary>
    /// <param name="settings">The settings.</param>
    /// <param name="expectedRevision">The revision read before editing; 0 if none exist yet.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The new revision, or a <see cref="ErrorKind.Conflict"/> error.</returns>
    Task<Result<long>> SaveAsync(GlobalSettings settings, long expectedRevision, CancellationToken cancellationToken);
}

using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Ports;

/// <summary>The export log of a tenant: one entry per exported declaration, only ever appended to.</summary>
public interface IExportLog
{
    /// <summary>Reads all entries of a tenant.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The entries in the order they were written (empty if nothing was exported yet), or an error if the log cannot be read.</returns>
    Task<Result<IReadOnlyList<ExportLogEntry>>> ReadAsync(TenantId tenant, CancellationToken cancellationToken);

    /// <summary>Appends an entry.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Success, or the error of writing.</returns>
    Task<Result> AppendAsync(TenantId tenant, ExportLogEntry entry, CancellationToken cancellationToken);
}

using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Ports;

/// <summary>The export log of a tenant: one entry per exported declaration, only ever appended to.</summary>
public interface IExportLog
{
    /// <summary>
    /// Reads all entries of a tenant. A damaged last line (what a crash while writing leaves) does not make the log unreadable: it is
    /// left out and named in the problems. Everything else that hides entries is an error, never an empty log: a damaged line in the
    /// middle, a line that this version does not understand, a file that is too large, a folder that cannot be reached.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The entries in the order they were written (empty if nothing was exported yet) and what was left out, or an error if the log cannot be read.</returns>
    Task<Result<ExportLogRead>> ReadAsync(TenantId tenant, CancellationToken cancellationToken);

    /// <summary>Appends an entry.</summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>Success, or the error of writing.</returns>
    Task<Result> AppendAsync(TenantId tenant, ExportLogEntry entry, CancellationToken cancellationToken);

    /// <summary>
    /// Reserves the export of a tenant: only one export per tenant runs from the check of the log to the entry in it, in this
    /// and in any other process, so two exports of the same invoice cannot both pass the check. Waits a little for another export.
    /// </summary>
    /// <param name="tenant">The tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The reservation, to be disposed when the export is done, or an error if another export keeps the tenant busy.</returns>
    Task<Result<IAsyncDisposable>> ReserveAsync(TenantId tenant, CancellationToken cancellationToken);
}

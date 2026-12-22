using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Lists and clears the open exports of a tenant: exports entered in the log as begun that never ended (crash, power failure, the log
/// could not be written after the files were published). Such an export stops every new export of its invoices (EXP020) until
/// somebody has looked in the customs software and said whether it has the declaration.
/// </summary>
/// <param name="log">The export log of the tenants.</param>
/// <param name="store">Tells whether a declaration file still waits in the output folder.</param>
/// <param name="tenants">The tenants, for the output folder.</param>
/// <param name="logContext">Who clears, for the log entries.</param>
/// <param name="time">The clock of the log entries.</param>
public sealed class OpenExportService(IExportLog log, IDeclarationFileStore store, ITenantRepository tenants, ExportLogContext logContext, TimeProvider time)
{
    // The folder the file was written to, as the log has it; older lines have none, then the folder configured today is all there is.
    private static string FolderOf(ExportLogEntry entry, Tenant tenant) =>
        entry.DeclarationFolder.Length > 0 ? entry.DeclarationFolder : tenant.Storage.DeclarationsFolder;

    /// <summary>Looks for the declaration file of an open export in the folder it was written to (the configured folder for older log lines).</summary>
    /// <param name="store">The file store.</param>
    /// <param name="entry">The open export.</param>
    /// <param name="tenant">The tenant.</param>
    /// <param name="machine">The name of this computer.</param>
    /// <returns>Whether the file is there, is not, or cannot be told (also for a local folder of another computer, or a server the settings do not name).</returns>
    internal static FilePresence Presence(IDeclarationFileStore store, ExportLogEntry entry, Tenant tenant, string machine)
    {
        var folder = FolderOf(entry, tenant);
        if (!LoggedFolders.MayLookIn(folder, tenant.Storage))
        {
            return FilePresence.Unknown;
        }

        // C:\... of another computer is another folder: that the file is not in the one here proves nothing.
        var presence = store.Probe(folder, tenant.Id.Value, entry.FileName);
        return presence == FilePresence.Absent
            && !string.Equals(entry.Machine, machine, StringComparison.OrdinalIgnoreCase)
            && store.IsOnLocalDrive(folder, tenant.Id.Value)
                ? FilePresence.Unknown
                : presence;
    }

    /// <summary>Lists the open exports of a tenant.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The open exports, oldest first, and what was left out of the log, or an error if the tenant or the log cannot be read.</returns>
    public async Task<Result<OpenExportList>> ListAsync(TenantId tenantId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        var loaded = await tenants.LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return loaded.Error!;
        }

        var read = await log.ReadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return ExportLogErrors.Unreadable(tenantId, read.Error!);
        }

        var exports = ExportLogStates.Current(read.Value.Entries)
            .Where(entry => entry.Status == ExportLogStatus.Started)
            .Select(entry => new OpenExport(entry, Presence(store, entry, loaded.Value.Value, logContext.Machine)))
            .ToList();
        return new OpenExportList(exports, read.Value.Problems);
    }

    /// <summary>
    /// Clears the open exports of an invoice: enters in the log whether the customs software has the declaration. Cleared as imported
    /// the invoice counts as exported (a new export is warned with EXP013); cleared as not imported it can be exported again as new.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="invoiceNumber">The invoice number (case ignored).</param>
    /// <param name="imported">Whether the customs software has the declaration.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>
    /// The exports that were cleared, or an error (none open, log unreadable, another export running, or cleared as not imported while
    /// a declaration file of the invoice still waits in the output folder).
    /// </returns>
    public Task<Result<IReadOnlyList<ExportLogEntry>>> ResolveAsync(TenantId tenantId, string invoiceNumber, bool imported, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(invoiceNumber);
        var number = invoiceNumber.Trim();
        return ResolveAsync(tenantId, number, entry => ExportLogStates.Names(entry, [number]), imported, cancellationToken);
    }

    /// <summary>
    /// Clears one open export, the one the user chose in the list: exactly this declaration, not every open export that names one of its
    /// invoices. Otherwise like <see cref="ResolveAsync(TenantId, string, bool, CancellationToken)"/>.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="open">The open export as <see cref="ListAsync"/> returned it.</param>
    /// <param name="imported">Whether the customs software has the declaration.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The export that was cleared, or an error (it is not open any more, log unreadable, another export running, file waiting).</returns>
    public Task<Result<IReadOnlyList<ExportLogEntry>>> ResolveAsync(TenantId tenantId, OpenExport open, bool imported, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(open);
        var chosen = open.Entry;
        return ResolveAsync(
            tenantId,
            string.Join(", ", chosen.InvoiceNumbers),
            entry => string.Equals(entry.OperationId, chosen.OperationId, StringComparison.Ordinal) && string.Equals(entry.FileName, chosen.FileName, StringComparison.Ordinal),
            imported,
            cancellationToken);
    }

    private async Task<Result<IReadOnlyList<ExportLogEntry>>> ResolveAsync(
        TenantId tenantId, string label, Func<ExportLogEntry, bool> selects, bool imported, CancellationToken cancellationToken)
    {
        // Like an export: nobody else writes the log between reading the open exports and clearing them.
        var reserved = await log.ReserveAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!reserved.IsSuccess)
        {
            return reserved.Error!;
        }

        await using var reservation = reserved.Value;
        var read = await log.ReadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return ExportLogErrors.Unreadable(tenantId, read.Error!);
        }

        var open = ExportLogStates.Current(read.Value.Entries)
            .Where(entry => entry.Status == ExportLogStatus.Started && selects(entry))
            .ToList();
        if (open.Count == 0)
        {
            return OperationError.Create(ErrorKind.NotFound, ExportMessageKeys.NoOpenExport, label, tenantId.Value);
        }

        // Not imported while the file still waits in the output folder would let the invoice be exported again next to a file that the
        // customs software can still pick up: two declarations. The file has to be gone first (picked up, or removed on purpose).
        if (!imported)
        {
            var loaded = await tenants.LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
            if (!loaded.IsSuccess)
            {
                return loaded.Error!;
            }

            var tenant = loaded.Value.Value;
            var presences = open.Select(entry => (Entry: entry, Presence: Presence(store, entry, tenant, logContext.Machine))).ToList();
            var waiting = presences.FirstOrDefault(known => known.Presence == FilePresence.Present);
            if (waiting.Entry is not null)
            {
                return OperationError.Create(ErrorKind.Conflict, ExportMessageKeys.ResolveFileWaiting, label, waiting.Entry.FileName);
            }

            // A folder that cannot be reached says nothing about the file: it may be waiting there. Only a proven absence lets it pass.
            var unknown = presences.FirstOrDefault(known => known.Presence == FilePresence.Unknown);
            if (unknown.Entry is not null)
            {
                return OperationError.Create(ErrorKind.Conflict, ExportMessageKeys.ResolveFolderUnknown, label, unknown.Entry.FileName, FolderOf(unknown.Entry, tenant));
            }
        }

        var cleared = new List<ExportLogEntry>();
        foreach (var entry in open)
        {
            // The line keeps what the export entered and says who cleared it and when.
            var line = entry with
            {
                Status = imported ? ExportLogStatus.ResolvedImported : ExportLogStatus.ResolvedNotImported,
                Timestamp = time.GetLocalNow(),
                User = logContext.User,
                Machine = logContext.Machine,
                ApplicationVersion = logContext.ApplicationVersion,
            };
            var appended = await log.AppendAsync(tenantId, line, cancellationToken).ConfigureAwait(false);
            if (!appended.IsSuccess)
            {
                return appended.Error!;
            }

            cleared.Add(line);
        }

        return cleared;
    }
}

/// <summary>The open exports of a tenant.</summary>
/// <param name="Exports">The open exports, oldest first.</param>
/// <param name="Problems">What could not be read of the log and was left out (a damaged last line), for the user; empty if everything was read.</param>
public sealed record OpenExportList(IReadOnlyList<OpenExport> Exports, IReadOnlyList<string> Problems);

/// <summary>An export that began and never ended.</summary>
/// <param name="Entry">The line that began it (time, user, invoices, name of the declaration file).</param>
/// <param name="Presence">Whether the declaration file is still in the output folder it was written to (then it is published and waits for the customs software), is not, or cannot be told.</param>
public sealed record OpenExport(ExportLogEntry Entry, FilePresence Presence)
{
    /// <summary>Gets a value indicating whether the declaration file is still in the output folder.</summary>
    public bool FileWaiting => Presence == FilePresence.Present;
}

using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Reads the history of a tenant from its export log: every declaration that was ever exported, in the state its last line gives it, and
/// where its files are. Nothing is written; the log is only read (a damaged last line is left out and named, as everywhere).
/// </summary>
/// <param name="log">The export log of the tenants.</param>
/// <param name="store">Tells whether a file is still in its folder.</param>
/// <param name="tenants">The tenants, for the folders.</param>
public sealed class ExportHistoryService(IExportLog log, IDeclarationFileStore store, ITenantRepository tenants)
{
    /// <summary>Lists the declarations of the export log of a tenant.</summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The declarations in the order of their first line (oldest first) with what could not be read, or an error if the log cannot be read.</returns>
    public async Task<Result<ExportHistory>> ListAsync(TenantId tenantId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        var read = await log.ReadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!read.IsSuccess)
        {
            return read.Error!;
        }

        return new ExportHistory(ExportLogStates.Declarations(read.Value.Entries), read.Value.Problems);
    }

    /// <summary>
    /// Says where the files of one declaration are and whether they are still there: the declaration file (in the folder it was written to),
    /// the corrected invoice and the archive copy of the declaration (in the folders the line names; lines written before the folders were
    /// logged fall back to the folders configured today). A file that the line does not name is left out. A folder on a server that the settings
    /// do not name is not looked at (its files are <see cref="FilePresence.Unknown"/>), because everybody who exports can write the log.
    /// </summary>
    /// <param name="tenantId">The tenant.</param>
    /// <param name="entry">The line of the declaration.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The files, or an error if the tenant cannot be read.</returns>
    public async Task<Result<IReadOnlyList<HistoryFile>>> FilesOfAsync(TenantId tenantId, ExportLogEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(entry);
        var loaded = await tenants.LoadAsync(tenantId, cancellationToken).ConfigureAwait(false);
        if (!loaded.IsSuccess)
        {
            return loaded.Error!;
        }

        var storage = loaded.Value.Value.Storage;
        var declarations = entry.DeclarationFolder.Length > 0 ? entry.DeclarationFolder : storage.DeclarationsFolder;
        var invoices = entry.InvoiceFolder.Length > 0 ? entry.InvoiceFolder : storage.InvoicesFolder;
        var archive = entry.ArchiveFolder.Length > 0
            ? entry.ArchiveFolder
            : storage.XmlArchiveFolder.Length > 0 ? storage.XmlArchiveFolder : storage.InvoicesFolder;
        var files = new List<HistoryFile>();
        Add(files, HistoryFileKind.Declaration, declarations, entry.FileName, loaded.Value.Value);
        Add(files, HistoryFileKind.CorrectedInvoice, invoices, entry.InvoiceFileName, loaded.Value.Value);
        Add(files, HistoryFileKind.Archive, archive, entry.ArchiveFileName, loaded.Value.Value);
        return files;
    }

    private void Add(List<HistoryFile> files, HistoryFileKind kind, string folderPattern, string name, Tenant tenant)
    {
        if (name.Length == 0)
        {
            return;
        }

        files.Add(LoggedFolders.ForeignServer(folderPattern, tenant.Storage) is { } server
            ? new HistoryFile(kind, name, null, FilePresence.Unknown) { ForeignServer = server }
            : new HistoryFile(kind, name, store.ResolveFolder(folderPattern, tenant.Id.Value), store.Probe(folderPattern, tenant.Id.Value, name)));
    }
}

/// <summary>The declarations of an export log.</summary>
/// <param name="Declarations">Every declaration, oldest first.</param>
/// <param name="Problems">What could not be read and was left out, for the user; empty if everything was read.</param>
public sealed record ExportHistory(IReadOnlyList<LoggedDeclaration> Declarations, IReadOnlyList<string> Problems);

/// <summary>Which file of a declaration.</summary>
public enum HistoryFileKind
{
    /// <summary>The declaration file for the customs software.</summary>
    Declaration = 0,

    /// <summary>The corrected invoice.</summary>
    CorrectedInvoice = 1,

    /// <summary>The archive copy of the declaration file.</summary>
    Archive = 2,
}

/// <summary>One file that an export wrote.</summary>
/// <param name="Kind">Which file it is.</param>
/// <param name="Name">The file name without folder.</param>
/// <param name="Folder">The folder as a full path; <see langword="null"/> if the folder cannot be used or must not be looked at.</param>
/// <param name="Presence">Whether the file is still in the folder.</param>
public sealed record HistoryFile(HistoryFileKind Kind, string Name, string? Folder, FilePresence Presence)
{
    /// <summary>Gets the server of the folder if the settings do not name it (then the folder was not looked at), or <see langword="null"/>.</summary>
    public string? ForeignServer { get; init; }
}

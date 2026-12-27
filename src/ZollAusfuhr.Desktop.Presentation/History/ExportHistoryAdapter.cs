using System.Globalization;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.History;

/// <summary>Reads the history with <see cref="ExportHistoryService"/> and enters refused declarations with <see cref="OpenExportService"/>.</summary>
public sealed class ExportHistoryAdapter(ExportHistoryService service, OpenExportService clearing, MessageCatalog messages) : IExportHistory
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <inheritdoc/>
    public async Task<HistoryView> ListAsync(string tenantId, CancellationToken cancellationToken)
    {
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new HistoryView { Problem = messages.Format(id.Error!) };
        }

        var listed = await Task.Run(() => service.ListAsync(id.Value, cancellationToken), cancellationToken).ConfigureAwait(false);
        return listed.IsSuccess
            ? new HistoryView { Rows = [.. listed.Value.Declarations.Select(Row)], Problems = listed.Value.Problems }
            : new HistoryView { Problem = DesktopText.Format("History_LogUnreadable", messages.Format(listed.Error!)) };
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<HistoryFileRow>> FilesAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return [];
        }

        var files = await Task.Run(() => service.FilesOfAsync(id.Value, row.Source, cancellationToken), cancellationToken).ConfigureAwait(false);
        return files.IsSuccess ? [.. files.Value.Select(FileRow)] : [];
    }

    /// <inheritdoc/>
    public async Task<HistoryMarking> MarkNotImportedAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new HistoryMarking(false, messages.Format(id.Error!));
        }

        var result = await Task.Run(() => clearing.MarkNotImportedAsync(id.Value, row.Source, cancellationToken), cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? new HistoryMarking(true, DesktopText.Format("OpenExports_ClearedNotImported", row.Invoices))
            : new HistoryMarking(false, messages.Format(result.Error!));
    }

    /// <summary>Turns a declaration of the export log that was never cleared into a row of the history.</summary>
    /// <param name="entry">The last line of the declaration.</param>
    public static HistoryRow Row(ExportLogEntry entry) => Row(new LoggedDeclaration(entry, entry));

    /// <summary>Turns a declaration of the export log into a row of the history. Time and user are those of the export, not of a later clearing.</summary>
    /// <param name="declaration">The declaration.</param>
    public static HistoryRow Row(LoggedDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        var entry = declaration.Current;
        var export = declaration.Export;
        var state = StateOf(entry.Status);
        return new HistoryRow(
            export.Timestamp,
            export.Timestamp.DateTime.ToString("g", German),
            export.User,
            string.Join(", ", entry.InvoiceNumbers),
            entry.Destination,
            string.Create(German, $"{entry.Value:N2} {entry.Currency}"),
            state,
            StateText(state),
            entry)
        {
            Export = export,
        };
    }

    /// <summary>Gets the state of the window for the state of a line of the export log.</summary>
    /// <param name="status">The state of the line.</param>
    public static HistoryState StateOf(ExportLogStatus status) => status switch
    {
        ExportLogStatus.Started => HistoryState.Open,
        ExportLogStatus.ResolvedImported => HistoryState.Completed,
        ExportLogStatus.ResolvedNotImported => HistoryState.NotImported,
        ExportLogStatus.RolledBack => HistoryState.RolledBack,
        _ => HistoryState.Created,
    };

    /// <summary>Gets the word for a state.</summary>
    /// <param name="state">The state.</param>
    public static string StateText(HistoryState state) => DesktopText.Get(state switch
    {
        HistoryState.Open => "History_StateOpen",
        HistoryState.Completed => "History_StateCompleted",
        HistoryState.NotImported => "History_StateNotImported",
        HistoryState.RolledBack => "History_StateRolledBack",
        _ => "History_StateCreated",
    });

    private static HistoryFileRow FileRow(HistoryFile file)
    {
        var presence = file.Presence switch
        {
            FilePresence.Present => HistoryFilePresence.Present,
            FilePresence.Unknown => HistoryFilePresence.Unknown,
            _ => HistoryFilePresence.Absent,
        };
        var label = DesktopText.Get(file.Kind switch
        {
            HistoryFileKind.CorrectedInvoice => "History_FileInvoice",
            HistoryFileKind.Archive => "History_FileArchive",
            _ => "History_FileDeclaration",
        });
        var text = DesktopText.Get(presence switch
        {
            HistoryFilePresence.Present => "History_FilePresent",
            HistoryFilePresence.Unknown => file.ForeignServer is null ? "History_FileUnknown" : "History_FileForeignServer",
            _ => file.Kind == HistoryFileKind.Declaration ? "History_FileAbsentDeclaration" : "History_FileAbsent",
        });
        return new HistoryFileRow(label, file.Name, file.Folder, presence, text);
    }
}

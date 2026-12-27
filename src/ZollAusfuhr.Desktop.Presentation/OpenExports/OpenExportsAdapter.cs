using System.Globalization;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.OpenExports;

/// <summary>Lists and clears the open exports with <see cref="OpenExportService"/>, the service behind <c>declaration resolve</c>.</summary>
public sealed class OpenExportsAdapter(OpenExportService service, MessageCatalog messages) : IOpenExports
{
    /// <inheritdoc/>
    public async Task<OpenExportsView> ListAsync(string tenantId, CancellationToken cancellationToken)
    {
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new OpenExportsView { Problem = messages.Format(id.Error!) };
        }

        var listed = await Task.Run(() => service.ListAsync(id.Value, cancellationToken), cancellationToken).ConfigureAwait(false);
        return listed.IsSuccess
            ? new OpenExportsView
            {
                Rows = [.. listed.Value.Exports.Select(Row)],
                LogNotice = listed.Value.Problems.Count == 0 ? string.Empty : DesktopText.Format("OpenExports_LogNotice", string.Join(" ", listed.Value.Problems)),
            }
            : new OpenExportsView { Problem = messages.Format(listed.Error!) };
    }

    /// <inheritdoc/>
    public async Task<OpenExportClearing> ClearAsync(string tenantId, OpenExportRow row, bool imported, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(row);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new OpenExportClearing(false, messages.Format(id.Error!));
        }

        var result = await Task.Run(() => service.ResolveAsync(id.Value, row.Source, imported, cancellationToken), cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? new OpenExportClearing(true, DesktopText.Format(imported ? "OpenExports_ClearedImported" : "OpenExports_ClearedNotImported", row.Invoices))
            : new OpenExportClearing(false, messages.Format(result.Error!));
    }

    /// <summary>Turns an open export of the core into a row of the list.</summary>
    /// <param name="open">The open export.</param>
    public static OpenExportRow Row(OpenExport open)
    {
        ArgumentNullException.ThrowIfNull(open);
        var entry = open.Entry;
        var file = open.Presence switch
        {
            FilePresence.Present => OpenExportFile.Waiting,
            FilePresence.Unknown => open.ForeignServer is null ? OpenExportFile.Unknown : OpenExportFile.ForeignServer,
            _ => OpenExportFile.Gone,
        };
        var started = DesktopText.Format("OpenExports_Started", entry.Timestamp.DateTime.ToString("g", CultureInfo.GetCultureInfo("de-DE")), entry.User);
        var text = DesktopText.Get(file switch
        {
            OpenExportFile.Waiting => "OpenExports_FileWaiting",
            OpenExportFile.Unknown => "OpenExports_FileUnknown",
            OpenExportFile.ForeignServer => "OpenExports_FileForeignServer",
            _ => "OpenExports_FileGone",
        });
        return new OpenExportRow(string.Join(", ", entry.InvoiceNumbers), started, entry.FileName, file, text, open);
    }
}

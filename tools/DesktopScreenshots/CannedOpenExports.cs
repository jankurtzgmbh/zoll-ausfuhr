using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>Lists invented open exports; nothing is cleared. For the pictures of „Offene Exporte klären“.</summary>
internal sealed class CannedOpenExports(IReadOnlyList<OpenExportRow> rows, string? problem = null) : IOpenExports
{
    public static CannedOpenExports Three() => new(
    [
        Row("900101-12012027", FilePresence.Absent, 10),
        Row("900102-12012027, 900103-12012027", FilePresence.Present, 25),
        Row("900104-12012027", FilePresence.Unknown, 40),
    ]);

    public static CannedOpenExports One() => new([Row("900101-12012027", FilePresence.Absent, 10)]);

    public static CannedOpenExports None() => new([]);

    public static CannedOpenExports Unreadable() => new([], "Das Exportprotokoll des Mandanten „MUSTER“ ist nicht lesbar. Es wurde nichts exportiert, weil eine schon angemeldete Rechnung sonst unbemerkt bliebe.");

    public Task<OpenExportsView> ListAsync(string tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(new OpenExportsView { Problem = problem, Rows = rows });

    public Task<OpenExportClearing> ClearAsync(string tenantId, OpenExportRow row, bool imported, CancellationToken cancellationToken) =>
        Task.FromResult(new OpenExportClearing(false, string.Empty));

    private static OpenExportRow Row(string invoices, FilePresence presence, int minute) => OpenExportsAdapter.Row(
        new OpenExport(
            new ExportLogEntry
            {
                Timestamp = new DateTimeOffset(2027, 1, 12, 9, minute, 0, TimeSpan.Zero),
                User = "mustermann",
                Machine = "PC-VERSAND-1",
                ApplicationVersion = "0.3.0-dev",
                InvoiceNumbers = [.. invoices.Split(", ")],
                Destination = "CH",
                Value = 1000m,
                Currency = "EUR",
                GrossMassKilograms = 100m,
                PreferenceMode = "None",
                FileName = "E_EXP_DAT_" + invoices.Split(',')[0] + "_20270112093000.xml",
                OperationId = "op-" + minute,
                Status = ExportLogStatus.Started,
            },
            presence));
}

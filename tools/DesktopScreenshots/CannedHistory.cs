using ZollAusfuhr.Desktop.Presentation.History;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>Lists an invented history; nothing is read from a log. For the pictures of „Verlauf“.</summary>
internal sealed class CannedHistory(IReadOnlyList<ExportLogEntry> entries, string? problem = null, IReadOnlyList<string>? logProblems = null, bool pickedUp = false) : IExportHistory
{
    public static CannedHistory Several() => new(
    [
        Entry("900101-12012027", 9, 10, ExportLogStatus.Published),
        Entry("900102-12012027, 900103-12012027", 9, 25, ExportLogStatus.Started),
        Entry("900104-12012027", 10, 5, ExportLogStatus.ResolvedImported),
        Entry("900105-12012027", 10, 40, ExportLogStatus.RolledBack),
        Entry("900106-12012027", 11, 15, ExportLogStatus.ResolvedNotImported),
        Entry("900107-12012027", 12, 8, ExportLogStatus.Published),
    ],
    logProblems: ["export-log.jsonl, Zeile 7 (beschädigt, ausgelassen)"]);

    /// <summary>One export „erzeugt“ whose declaration file is gone: „Nicht in Z-ATLAS“ is active.</summary>
    public static CannedHistory PickedUp() => new([Entry("900107-12012027", 12, 8, ExportLogStatus.Published)], pickedUp: true);

    public static CannedHistory None() => new([]);

    public static CannedHistory Unreadable() => new([], "Das Exportprotokoll ist nicht lesbar. Das Exportprotokoll des Mandanten „MUSTER“ ist nicht lesbar.");

    public Task<HistoryView> ListAsync(string tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(new HistoryView { Problem = problem, Rows = [.. entries.Select(ExportHistoryAdapter.Row)], Problems = logProblems ?? [] });

    public Task<IReadOnlyList<HistoryFileRow>> FilesAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken)
    {
        IReadOnlyList<HistoryFileRow> files =
        [
            pickedUp
                ? new HistoryFileRow("Anmeldung", row.Source.FileName, @"C:\Zoll\MUSTER\XML", HistoryFilePresence.Absent, DesktopText.Get("History_FileAbsentDeclaration"))
                : new HistoryFileRow("Anmeldung", row.Source.FileName, @"C:\Zoll\MUSTER\XML", HistoryFilePresence.Present, "vorhanden"),
            new HistoryFileRow("Korrigierte Rechnung", row.Source.InvoiceFileName, @"C:\Zoll\MUSTER\HR", HistoryFilePresence.Present, "vorhanden"),
            new HistoryFileRow("Archivkopie", row.Source.ArchiveFileName, @"C:\Zoll\MUSTER\HR", HistoryFilePresence.Absent, "nicht mehr im Ordner"),
        ];
        return Task.FromResult(files);
    }

    private static ExportLogEntry Entry(string invoices, int day, int minute, ExportLogStatus status) => new()
    {
        Timestamp = new DateTimeOffset(2027, 1, day, 9, minute, 0, TimeSpan.Zero),
        User = "mustermann",
        Machine = "PC-VERSAND-1",
        ApplicationVersion = "0.3.0-dev",
        InvoiceNumbers = [.. invoices.Split(", ")],
        DeliveryNoteReference = "LS-" + invoices[..6],
        Destination = "CH",
        Value = 1234.5m,
        Currency = "EUR",
        GrossMassKilograms = 100.25m,
        PreferenceMode = "None",
        FileName = "E_EXP_DAT_" + invoices.Split(',')[0] + "_20270112093000.xml",
        InvoiceFileName = "Rechnung_" + invoices.Split(',')[0] + ".pdf",
        ArchiveFileName = "E_EXP_DAT_" + invoices.Split(',')[0] + ".xml",
        AcceptedWarnings = status == ExportLogStatus.Published ? ["INV012"] : [],
        OperationId = "op-" + day + "-" + minute,
        Status = status,
    };

    public Task<HistoryMarking> MarkNotImportedAsync(string tenantId, HistoryRow row, CancellationToken cancellationToken) =>
        Task.FromResult(new HistoryMarking(false, string.Empty));
}

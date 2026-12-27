using ZollAusfuhr.Desktop.Presentation.Dialogs;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.OpenExports;

/// <summary>Where the dialog „Offene Exporte klären“ stands.</summary>
public enum OpenExportsPhase
{
    /// <summary>The list is being read.</summary>
    Loading = 0,

    /// <summary>The list is shown; the user chooses.</summary>
    Ready = 1,

    /// <summary>An entry is being written to the export log.</summary>
    Clearing = 2,
}

/// <summary>
/// The logic of the dialog „Offene Exporte klären“: the open exports of the tenant, the two answers „In Z-ATLAS vorhanden“ and „Nicht in
/// Z-ATLAS“ (each after a confirmation, because an entry in the log cannot be taken back), and why an answer is not possible. The form only
/// shows it.
/// </summary>
public sealed class OpenExportsPresenter(IOpenExports openExports, string tenantId)
{
    private readonly List<ClearedExport> cleared = [];
    private List<OpenExportRow> known = [];
    private OpenExportRow? selected;
    private int loadRun;

    /// <summary>Gets where the dialog stands.</summary>
    public OpenExportsPhase Phase { get; private set; } = OpenExportsPhase.Loading;

    /// <summary>Gets the open exports, oldest first.</summary>
    public IReadOnlyList<OpenExportRow> Rows { get; private set; } = [];

    /// <summary>Gets why the list cannot be shown; <see langword="null"/> if it is.</summary>
    public string? Problem { get; private set; }

    /// <summary>Gets the sentence about the last answer (what was entered, or why nothing was); empty before the first.</summary>
    public string Notice { get; private set; } = string.Empty;

    /// <summary>Gets the number of exports cleared since the dialog was opened.</summary>
    public int ClearedCount => cleared.Count;

    /// <summary>Gets the exports cleared since the dialog was opened, with the answer for each.</summary>
    public IReadOnlyList<ClearedExport> Cleared => cleared;

    /// <summary>Gets the invoice numbers of the exports that are still open, by the last list that could be read.</summary>
    public IReadOnlyCollection<string> StillOpen => [.. known.SelectMany(row => row.Source.Entry.InvoiceNumbers)];

    /// <summary>Gets the chosen open export; <see langword="null"/> if none is chosen.</summary>
    public OpenExportRow? Selected => selected;

    /// <summary>Gets the line above the list: how many exports are open, or that none is, and what could not be read of the log.</summary>
    public string Summary => Phase == OpenExportsPhase.Loading
        ? DesktopText.Get("OpenExports_Loading")
        : Problem is not null ? string.Empty : (BannerText(Rows.Count, noneText: DesktopText.Get("OpenExports_None")) + " " + LogNotice).TrimEnd();

    /// <summary>Gets the sentence about what could not be read of the log (the list may lack it); empty if everything was read.</summary>
    public string LogNotice { get; private set; } = string.Empty;

    /// <summary>Gets a value indicating whether „In Z-ATLAS vorhanden“ is possible: an export is chosen. It is allowed while the file still waits.</summary>
    public bool CanClearImported => Phase == OpenExportsPhase.Ready && selected is not null;

    /// <summary>Gets a value indicating whether „Nicht in Z-ATLAS“ is possible: an export is chosen and its file is proven gone from the output folder.</summary>
    public bool CanClearNotImported => Phase == OpenExportsPhase.Ready && selected is { File: OpenExportFile.Gone };

    /// <summary>Gets the line that says what the chosen export needs, or why „Nicht in Z-ATLAS“ is not active; empty if nothing is chosen.</summary>
    public string Hint => Phase != OpenExportsPhase.Ready || selected is null
        ? string.Empty
        : DesktopText.Get(selected.File switch
        {
            OpenExportFile.Waiting => "OpenExports_HintWaiting",
            OpenExportFile.Unknown => "OpenExports_HintUnknown",
            OpenExportFile.ForeignServer => "OpenExports_HintForeignServer",
            _ => "OpenExports_HintGone",
        });

    /// <summary>Gets the text of the banner of the main window: how many exports are open and that they block their invoices.</summary>
    /// <param name="count">The number of open exports.</param>
    /// <param name="noneText">What is returned for none.</param>
    public static string BannerText(int count, string noneText = "") => count switch
    {
        <= 0 => noneText,
        1 => DesktopText.Get("OpenExports_BannerOne"),
        _ => DesktopText.Format("OpenExports_BannerMany", count),
    };

    /// <summary>Reads the list. A problem ends in <see cref="Problem"/>; a chosen export that is no longer open is no longer chosen.</summary>
    /// <remarks>While an answer is written nothing is read (it is read afterwards anyway); of several readings only the last one counts.</remarks>
    /// <param name="cancellationToken">Cancels the reading.</param>
    public Task LoadAsync(CancellationToken cancellationToken) =>
        Phase == OpenExportsPhase.Clearing ? Task.CompletedTask : ReadAsync(cancellationToken);

    private async Task ReadAsync(CancellationToken cancellationToken)
    {
        var run = ++loadRun;
        Phase = OpenExportsPhase.Loading;
        OpenExportsView view;
        try
        {
            view = await openExports.ListAsync(tenantId, cancellationToken).ConfigureAwait(true);
        }
        catch (Exception) when (run != loadRun)
        {
            return;
        }

        if (run != loadRun)
        {
            return;
        }

        Problem = view.Problem;
        Rows = view.Rows;
        if (view.Problem is null)
        {
            known = [.. view.Rows];
        }

        LogNotice = view.LogNotice;
        selected = selected is null ? null : Rows.FirstOrDefault(row => Same(row, selected));
        Phase = OpenExportsPhase.Ready;
    }

    /// <summary>Chooses an open export of the list. Anything that is not in the list clears the choice.</summary>
    /// <param name="index">The position in <see cref="Rows"/>.</param>
    public void Select(int index)
    {
        if (Phase == OpenExportsPhase.Clearing)
        {
            return;
        }

        selected = index >= 0 && index < Rows.Count ? Rows[index] : null;
    }

    /// <summary>Gets the question asked before the answer is entered.</summary>
    /// <param name="imported">Whether the answer is „In Z-ATLAS vorhanden“.</param>
    /// <returns>The confirmation, or <see langword="null"/> if the answer is not possible now.</returns>
    public ConfirmContent? Confirmation(bool imported)
    {
        if (selected is not { } row || !(imported ? CanClearImported : CanClearNotImported))
        {
            return null;
        }

        return new ConfirmContent
        {
            Caption = DesktopText.Get("App_Name"),
            Heading = DesktopText.Format(imported ? "OpenExports_ConfirmImported" : "OpenExports_ConfirmNotImported", row.Invoices),
            Text = DesktopText.Get(imported ? "OpenExports_ConfirmImportedText" : "OpenExports_ConfirmNotImportedText"),
            ConfirmButton = DesktopText.Get(imported ? "OpenExports_Imported" : "OpenExports_NotImported"),
            CancelButton = DesktopText.Get("Common_Cancel"),
        };
    }

    /// <summary>
    /// Enters the answer for the chosen export in the export log, then reads the list again. Only one answer is entered at a time: a second
    /// click while the first is written does nothing.
    /// </summary>
    /// <param name="imported">Whether the customs software has the declaration.</param>
    /// <param name="cancellationToken">Cancels the clearing before anything is entered.</param>
    /// <returns>Whether the answer was entered.</returns>
    public async Task<bool> ClearAsync(bool imported, CancellationToken cancellationToken)
    {
        if (selected is not { } row || !(imported ? CanClearImported : CanClearNotImported))
        {
            return false;
        }

        Phase = OpenExportsPhase.Clearing;
        loadRun++;
        OpenExportClearing result;
        try
        {
            result = await openExports.ClearAsync(tenantId, row, imported, cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            Phase = OpenExportsPhase.Ready;
            throw;
        }
#pragma warning disable CA1031 // Whether the entry was written is not known: the list is read again and says.
        catch (Exception)
#pragma warning restore CA1031
        {
            result = new OpenExportClearing(false, DesktopText.Get("OpenExports_ClearFailed"));
        }

        Notice = result.Message;
        if (result.Cleared)
        {
            cleared.Add(new ClearedExport(row.Source.Entry.InvoiceNumbers, imported));
            known.RemoveAll(other => Same(other, row));
            selected = null;
        }

        // The log decides what is still open (another user may have cleared it, an export may have ended): always read it again.
        try
        {
            await ReadAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
#pragma warning disable CA1031 // The answer is entered; only the list could not be read again.
        catch (Exception)
#pragma warning restore CA1031
        {
            Problem = DesktopText.Get("OpenExports_ReloadFailed");
            Rows = [];
            selected = null;
            Phase = OpenExportsPhase.Ready;
        }

        return result.Cleared;
    }

    private static bool Same(OpenExportRow a, OpenExportRow b) =>
        string.Equals(a.Source.Entry.OperationId, b.Source.Entry.OperationId, StringComparison.Ordinal)
        && string.Equals(a.FileName, b.FileName, StringComparison.Ordinal);
}

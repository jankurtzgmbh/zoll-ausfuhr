using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.OpenExports;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>
/// The documents the user loaded for one tenant, and their checks. PDFs are added by drag and drop, <c>Strg+O</c> or the command line; each is
/// read and checked in the background, one after the other, with progress and „Abbrechen“. It computes the lines and the texts of the list
/// and holds no rule of its own: the check is <see cref="IDocumentChecker"/>.
/// </summary>
/// <param name="checker">Reads and checks one document.</param>
/// <param name="tenantId">The code of the tenant whose rules apply.</param>
/// <param name="stamps">Tells whether a file is still the one that was checked; without it a replaced file is not noticed.</param>
public sealed class DocumentList(IDocumentChecker checker, string tenantId, IFileStampSource? stamps = null)
{
    private readonly List<DocumentEntry> entries = [];
    private CancellationTokenSource? run;
    private int runDone;
    private int nextId;
    private string notice = string.Empty;

    /// <summary>Raised whenever <see cref="State"/> changes: a document was added, removed or checked, or the progress moved.</summary>
    public event EventHandler? Changed;

    /// <summary>Gets the documents, in the order they were added.</summary>
    public IReadOnlyList<DocumentEntry> Entries => entries;

    /// <summary>Gets whether documents are being checked right now.</summary>
    public bool IsChecking => run is not null;

    /// <summary>Gets what the list shows now.</summary>
    public DocumentListState State => BuildState();

    /// <summary>Adds PDFs to the list. Files that are in it already and files that are not PDFs are left out and named in <see cref="DocumentListState.Notice"/>.</summary>
    /// <param name="paths">The full paths the user gave; the window makes relative ones full.</param>
    /// <returns>How many files were added and why the others were not.</returns>
    public AddResult Add(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        int added = 0, already = 0, notPdf = 0;
        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw) || !IsPdf(raw))
            {
                notPdf++;
                continue;
            }

            var path = raw.Trim();
            var existing = entries.Find(entry => string.Equals(entry.Path, path, StringComparison.OrdinalIgnoreCase));
            if (existing is null)
            {
                entries.Add(new DocumentEntry(nextId++, path));
                added++;
            }
            else
            {
                // A document whose check was cancelled is checked again when the user loads it again, and so is a file that is not the one
                // that was checked (it was replaced under the same path): the result in the list would not be about the file any more.
                if (existing.Status == DocumentStatus.NotChecked)
                {
                    existing.Status = DocumentStatus.Queued;
                    added++;
                }
                else if (HasChanged(existing))
                {
                    Requeue(existing);
                    added++;
                }
                else
                {
                    already++;
                }
            }
        }

        var result = new AddResult(added, already, notPdf);
        notice = Notice(result);
        OnChanged();
        return result;
    }

    /// <summary>
    /// Checks every document that waits, one after the other, and returns when all are done or the user cancelled.
    /// A call while a run is going on returns at once: the running one also takes what was added meanwhile.
    /// </summary>
    /// <param name="cancellationToken">Closing the window cancels the run.</param>
    public async Task CheckPendingAsync(CancellationToken cancellationToken)
    {
        if (run is not null)
        {
            return;
        }

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        run = cancellation;
        runDone = 0;
        try
        {
            while (!cancellation.IsCancellationRequested && entries.Find(entry => entry.Status == DocumentStatus.Queued) is { } next)
            {
                await CheckAsync(next, cancellation.Token).ConfigureAwait(true);
                runDone++;
            }
        }
        finally
        {
            // Documents that wait are only given up when the window closes. After „Abbrechen“ they were given up already; those that were
            // added since (the user cancelled and loaded the next PDF at once) wait for the run that follows.
            foreach (var entry in entries.Where(entry => entry.Status == DocumentStatus.Checking || (entry.Status == DocumentStatus.Queued && cancellationToken.IsCancellationRequested)))
            {
                entry.Status = DocumentStatus.NotChecked;
            }

            run = null;
            OnChanged();
        }

        if (!cancellationToken.IsCancellationRequested && entries.Exists(entry => entry.Status == DocumentStatus.Queued))
        {
            await CheckPendingAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Stops the checks that are running. Documents not yet checked stay in the list as „nicht geprüft“.</summary>
    public void CancelChecking()
    {
        if (run is null)
        {
            return;
        }

        foreach (var entry in entries.Where(entry => entry.Status == DocumentStatus.Queued))
        {
            entry.Status = DocumentStatus.NotChecked;
        }

        run.Cancel();
        OnChanged();
    }

    /// <summary>
    /// Sets what the user gave by hand for a document and queues it for a new check. Its earlier result stays visible until the new one is
    /// there. The caller starts the check with <see cref="CheckPendingAsync"/>.
    /// </summary>
    /// <param name="entryIndex">The position of the document.</param>
    /// <param name="manual">The entries; <see cref="ManualInput.None"/> takes them back.</param>
    public void SetManual(int entryIndex, ManualInput manual)
    {
        ArgumentNullException.ThrowIfNull(manual);
        if (entryIndex < 0 || entryIndex >= entries.Count)
        {
            return;
        }

        var entry = entries[entryIndex];
        entry.Manual = manual;
        Requeue(entry);
        OnChanged();
    }

    /// <summary>
    /// Queues a document for a new check with what was given by hand kept (F5 „Neu prüfen“), for example after the PDF was replaced. Its earlier
    /// result stays visible until the new one is there. The caller starts the check with <see cref="CheckPendingAsync"/>.
    /// </summary>
    /// <param name="entryId">The <see cref="DocumentEntry.Id"/> of the document.</param>
    public void Recheck(int entryId)
    {
        if (Find(entryId) is not { } entry)
        {
            return;
        }

        Requeue(entry);
        OnChanged();
    }

    /// <summary>
    /// Queues every checked document for a new check, after the settings of the tenant changed. Documents that are exported (or whose export is
    /// open) keep their state, so that they are not offered for export again. The caller starts the check with <see cref="CheckPendingAsync"/>.
    /// </summary>
    public void RecheckAll()
    {
        foreach (var entry in entries.Where(entry => entry.Status is not (DocumentStatus.Exported or DocumentStatus.ExportOpen or DocumentStatus.NotChecked)))
        {
            Requeue(entry);
        }

        OnChanged();
    }

    /// <summary>
    /// Marks a document after its export: „erzeugt“ or „Export offen“. Neither is checked again by itself; a new check (F5) or new entries
    /// bring the document back to the state of its check.
    /// </summary>
    /// <param name="entryId">The <see cref="DocumentEntry.Id"/> of the document.</param>
    /// <param name="status"><see cref="DocumentStatus.Exported"/> or <see cref="DocumentStatus.ExportOpen"/>.</param>
    public void MarkExported(int entryId, DocumentStatus status)
    {
        if (status is not (DocumentStatus.Exported or DocumentStatus.ExportOpen) || Find(entryId) is not { } entry)
        {
            return;
        }

        entry.Status = status;
        entry.Cleared.Clear();
        OnChanged();
    }

    /// <summary>
    /// Brings the documents with an open export up to date after exports were cleared by hand: „erzeugt“ if the customs software
    /// has every declaration of the document; otherwise the document is checked again and can be exported (the check of the export log then
    /// says which invoices were exported). A document with another export that is still open stays open, and the answers so far are kept for
    /// the next time.
    /// The caller starts the check with <see cref="CheckPendingAsync"/>.
    /// </summary>
    /// <param name="cleared">The exports cleared, with the answer for each.</param>
    /// <param name="stillOpen">The invoice numbers of the exports that are still open.</param>
    public void ApplyClearing(IReadOnlyList<ClearedExport> cleared, IReadOnlyCollection<string> stillOpen)
    {
        ArgumentNullException.ThrowIfNull(cleared);
        ArgumentNullException.ThrowIfNull(stillOpen);
        foreach (var entry in entries.Where(entry => entry.Status == DocumentStatus.ExportOpen))
        {
            var numbers = entry.Check?.Invoices.Select(invoice => invoice.Number).ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];
            var answers = cleared.Where(export => export.InvoiceNumbers.Any(numbers.Contains)).ToList();
            foreach (var answer in answers)
            {
                foreach (var number in answer.InvoiceNumbers)
                {
                    entry.Cleared[number] = answer.Imported;
                }
            }

            if (answers.Count == 0 || stillOpen.Any(numbers.Contains))
            {
                continue;
            }

            // An invoice without an answer here was cleared by somebody else: the check finds out.
            if (numbers.All(number => entry.Cleared.TryGetValue(number, out var imported) && imported))
            {
                entry.Status = DocumentStatus.Exported;
            }
            else
            {
                Requeue(entry);
            }

            entry.Cleared.Clear();
        }

        OnChanged();
    }

    /// <summary>
    /// Checks the documents „erzeugt“ again whose declaration was entered as not in the customs software: they can be exported again.
    /// The caller starts the check with <see cref="CheckPendingAsync"/>.
    /// </summary>
    /// <param name="invoiceNumbers">The invoice numbers of the declarations.</param>
    public void ApplyNotImported(IReadOnlyCollection<string> invoiceNumbers)
    {
        ArgumentNullException.ThrowIfNull(invoiceNumbers);
        foreach (var entry in entries.Where(entry => entry.Status == DocumentStatus.Exported))
        {
            if (entry.Check?.Invoices.Any(invoice => invoiceNumbers.Contains(invoice.Number, StringComparer.OrdinalIgnoreCase)) == true)
            {
                Requeue(entry);
            }
        }

        OnChanged();
    }

    // A document that is being checked now is checked again as soon as that check is done: it used the old file or the old entries.
    private static void Requeue(DocumentEntry entry)
    {
        if (entry.Status == DocumentStatus.Checking)
        {
            // The running check used the old entries: it is repeated as soon as it is done.
            entry.Recheck = true;
        }
        else
        {
            entry.Status = DocumentStatus.Queued;
        }
    }

    // A file that cannot be read has no stamp and counts as unchanged.
    private bool HasChanged(DocumentEntry entry) =>
        stamps is not null && entry.Stamp is { } checkedFile && stamps.StampOf(entry.Path) is { } now && now != checkedFile;

    /// <summary>Removes a document from the list. The file itself is not touched.</summary>
    /// <param name="entryIndex">The position of the document.</param>
    public void Remove(int entryIndex)
    {
        if (entryIndex < 0 || entryIndex >= entries.Count)
        {
            return;
        }

        var entry = entries[entryIndex];
        entries.RemoveAt(entryIndex);
        entry.Cancellation?.Cancel();
        OnChanged();
    }

    /// <summary>Removes a document by its identity. Unlike a position it still names the same document when the list changed meanwhile.</summary>
    /// <param name="entryId">The <see cref="DocumentEntry.Id"/> of the document.</param>
    public void RemoveEntry(int entryId) => Remove(entries.FindIndex(entry => entry.Id == entryId));

    /// <summary>Finds a document by its identity.</summary>
    /// <param name="entryId">The <see cref="DocumentEntry.Id"/> of the document.</param>
    /// <returns>The document, or <see langword="null"/> if it was removed.</returns>
    public DocumentEntry? Find(int entryId) => entries.Find(entry => entry.Id == entryId);

    private async Task CheckAsync(DocumentEntry entry, CancellationToken runToken)
    {
        using var own = CancellationTokenSource.CreateLinkedTokenSource(runToken);
        entry.Cancellation = own;
        entry.Stamp = stamps?.StampOf(entry.Path);
        entry.Status = DocumentStatus.Checking;
        OnChanged();
        DocumentCheck? check = null;
        var cancelled = false;
        try
        {
            check = await checker.CheckAsync(tenantId, entry.Path, entry.Manual, own.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            cancelled = true;
        }
#pragma warning disable CA1031 // Whatever goes wrong with one file is shown on that file; the other documents are still checked.
        catch (Exception)
#pragma warning restore CA1031
        {
            check = new DocumentCheck { ReadProblem = DesktopText.Get("Documents_CheckFailed") };
        }

        entry.Cancellation = null;
        if (entries.Contains(entry))
        {
            entry.Check = check;
            entry.Status = cancelled ? DocumentStatus.NotChecked : entry.Recheck ? DocumentStatus.Queued : check!.Status;
            entry.Recheck = false;
        }
    }

    private DocumentListState BuildState()
    {
        var rows = new List<DocumentRow>();
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            rows.Add(new DocumentRow
            {
                EntryId = entry.Id,
                EntryIndex = index,
                Status = entry.Status,
                Symbol = Symbol(entry.Status),
                StatusWord = StatusWord(entry.Status),
                StatusText = StatusText(entry.Status),
                Name = entry.FileName,
                Findings = entry.Check is null ? string.Empty : FindingsText(entry.Check.Errors, entry.Check.Warnings, entry.Status),
                ToolTip = entry.Check?.ReadProblem is { } problem ? entry.Path + Environment.NewLine + problem : entry.Path,
            });
            if (entry.Check is { Invoices.Count: > 1 } check)
            {
                rows.AddRange(check.Invoices.Select((invoice, invoiceIndex) => new DocumentRow
                {
                    EntryId = entry.Id,
                    EntryIndex = index,
                    InvoiceIndex = invoiceIndex,
                    IsInvoice = true,
                    Status = invoice.Status,
                    Symbol = Symbol(invoice.Status),
                    StatusWord = StatusWord(invoice.Status),
                    StatusText = StatusText(invoice.Status),
                    Name = DesktopText.Format("Documents_InvoiceLine", invoice.Number, invoice.FirstPage),
                    Findings = FindingsText(invoice.Errors, invoice.Warnings, invoice.Status),
                    ToolTip = entry.Path,
                }));
            }
        }

        var checking = run is not null;
        var runTotal = Math.Max(runDone + entries.Count(entry => entry.Status is DocumentStatus.Queued or DocumentStatus.Checking), 1);
        return new DocumentListState
        {
            Rows = rows,
            DocumentCount = entries.Count,
            Summary = Summary(),
            IsChecking = checking,
            ProgressText = checking ? DesktopText.Format("Documents_Progress", Math.Min(runDone + 1, runTotal), runTotal) : string.Empty,
            ProgressValue = checking ? runDone : 0,
            ProgressMax = checking ? runTotal : 0,
            Notice = notice,
        };
    }

    // „3 Dokumente · 1 bereit · 1 prüfen · 1 Daten fehlen“: only the states that occur.
    private string Summary()
    {
        if (entries.Count == 0)
        {
            return string.Empty;
        }

        var parts = new List<string>
        {
            entries.Count == 1 ? DesktopText.Get("Documents_CountOne") : DesktopText.Format("Documents_CountMany", entries.Count),
        };
        foreach (var status in new[]
        {
            DocumentStatus.Ready, DocumentStatus.Review, DocumentStatus.DataMissing, DocumentStatus.Unreadable,
            DocumentStatus.Exported, DocumentStatus.ExportOpen,
            DocumentStatus.NotChecked, DocumentStatus.Checking, DocumentStatus.Queued,
        })
        {
            var count = entries.Count(entry => entry.Status == status);
            if (count > 0)
            {
                parts.Add(count + " " + StatusWord(status));
            }
        }

        return string.Join(DesktopText.Get("Documents_SummarySeparator"), parts);
    }

    private static string Notice(AddResult result)
    {
        var skipped = result.AlreadyListed + result.NotPdf;
        if (skipped == 0)
        {
            return string.Empty;
        }

        var reason = (result.AlreadyListed, result.NotPdf) switch
        {
            ( > 0, 0) => DesktopText.Get("Documents_ReasonListed"),
            (0, > 0) => DesktopText.Get("Documents_ReasonNotPdf"),
            _ => DesktopText.Get("Documents_ReasonBoth"),
        };
        return DesktopText.Format(skipped == 1 ? "Documents_SkippedOne" : "Documents_SkippedMany", skipped, reason);
    }

    private static string FindingsText(int errors, int warnings, DocumentStatus status)
    {
        var parts = new List<string>();
        if (errors > 0)
        {
            parts.Add(errors == 1 ? DesktopText.Get("Documents_ErrorOne") : DesktopText.Format("Documents_ErrorMany", errors));
        }

        if (warnings > 0)
        {
            parts.Add(warnings == 1 ? DesktopText.Get("Documents_WarningOne") : DesktopText.Format("Documents_WarningMany", warnings));
        }

        return parts.Count > 0
            ? string.Join(DesktopText.Get("Documents_SummarySeparator"), parts)
            : status == DocumentStatus.Ready ? DesktopText.Get("Documents_NoFindings") : string.Empty;
    }

    private static string StatusText(DocumentStatus status) => DesktopText.Format("Documents_StatusText", Symbol(status), StatusWord(status));

    /// <summary>Gets the word of a status: bereit, prüfen, Daten fehlen, …</summary>
    /// <param name="status">The status.</param>
    public static string StatusWord(DocumentStatus status) => DesktopText.Get(status switch
    {
        DocumentStatus.Queued => "Documents_StatusQueued",
        DocumentStatus.Checking => "Documents_StatusChecking",
        DocumentStatus.Ready => "Documents_StatusReady",
        DocumentStatus.Review => "Documents_StatusReview",
        DocumentStatus.DataMissing => "Documents_StatusDataMissing",
        DocumentStatus.Unreadable => "Documents_StatusUnreadable",
        DocumentStatus.Exported => "Documents_StatusExported",
        DocumentStatus.ExportOpen => "Documents_StatusExportOpen",
        _ => "Documents_StatusNotChecked",
    });

    /// <summary>Gets the symbol of a status. It always comes with the word.</summary>
    /// <param name="status">The status.</param>
    public static string Symbol(DocumentStatus status) => DesktopText.Get(status switch
    {
        DocumentStatus.Ready => "Documents_SymbolReady",
        DocumentStatus.Exported => "Documents_SymbolExported",
        DocumentStatus.ExportOpen => "Documents_SymbolExportOpen",
        DocumentStatus.Review => "Documents_SymbolReview",
        DocumentStatus.DataMissing or DocumentStatus.Unreadable => "Documents_SymbolMissing",
        _ => "Documents_SymbolWaiting",
    });

    private static bool IsPdf(string path) => path.Trim().EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}

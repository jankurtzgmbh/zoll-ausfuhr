using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>One document in the batch export: what it is, its review, the boxes the user ticked, and how it ended.</summary>
public sealed class BatchItem
{
    internal BatchItem(BatchDocument document) => Document = document;

    /// <summary>Gets the document.</summary>
    public BatchDocument Document { get; }

    /// <summary>Gets the review of the export; <see langword="null"/> for a document that is not reviewed (not „bereit“ or „prüfen“) or before the review is made.</summary>
    public ExportReviewView? Review { get; internal set; }

    /// <summary>Gets a value indicating whether the box „Warnungen gesehen“ of the document is ticked.</summary>
    public bool WarningsSeen { get; internal set; }

    /// <summary>Gets a value indicating whether the box „bewusst noch einmal exportieren“ of the document is ticked.</summary>
    public bool DuplicateSeen { get; internal set; }

    /// <summary>Gets how the document ended; <see cref="BatchEnd.Waiting"/> until the batch has run.</summary>
    public BatchEnd End { get; internal set; }

    /// <summary>Gets what the export of the document returned, if it was tried.</summary>
    public ExportResultView? Result { get; internal set; }

    /// <summary>Gets the warnings other than an earlier export of the same invoice: all of them are covered by one box.</summary>
    public IReadOnlyList<ExportFinding> Warnings => Review?.Findings.Where(finding => IsWarning(finding) && !IsDuplicate(finding)).ToList() ?? [];

    /// <summary>Gets the warnings that an invoice of the document was exported before (<c>EXP013</c>): they need a box of their own.</summary>
    public IReadOnlyList<ExportFinding> Duplicates => Review?.Findings.Where(finding => IsWarning(finding) && IsDuplicate(finding)).ToList() ?? [];

    /// <summary>Gets a value indicating whether the document is exported if the batch is released now.</summary>
    public bool WillBeExported => Decision == BatchDecision.Export;

    /// <summary>Gets a value indicating whether an open export blocks the document (<c>EXP020</c> to <c>EXP022</c>): it has to be cleared first.</summary>
    public bool BlockedByOpenExport => Review?.Findings.Any(finding => finding.Code is "EXP020" or "EXP021" or "EXP022") == true;

    /// <summary>Gets what happens to the document if the batch is released now.</summary>
    public BatchDecision Decision =>
        Document.Status is not (DocumentStatus.Ready or DocumentStatus.Review) ? BatchDecision.NotReady
        : Review is null || Review.Problem is not null ? BatchDecision.ReviewFailed
        : Review.IsBlocked ? BatchDecision.Blocked
        : Warnings.Count > 0 && !WarningsSeen ? BatchDecision.WarningsUnseen
        : Duplicates.Count > 0 && !DuplicateSeen ? BatchDecision.DuplicateUnseen
        : BatchDecision.Export;

    private static bool IsWarning(ExportFinding finding) => finding.Level == FindingLevel.Warning;

    private static bool IsDuplicate(ExportFinding finding) => finding.Code == "EXP013";
}

/// <summary>Where the batch dialog stands.</summary>
public enum BatchPhase
{
    /// <summary>The documents are being reviewed, one after the other.</summary>
    Loading = 0,

    /// <summary>The reviews are shown; the user ticks the boxes and decides.</summary>
    Review = 1,

    /// <summary>The documents are being exported, one after the other.</summary>
    Running = 2,

    /// <summary>The batch is over; the result of every document is shown.</summary>
    Done = 3,
}

/// <summary>
/// The logic of the batch export (plan 3.4, F2): every document is reviewed with the same service as the single export, the user ticks one
/// box „Warnungen gesehen“ per document (and one more for an invoice exported before), and the documents are then exported one after the
/// other, each on its own and each only if it still is what its review showed (<see cref="ExportReviewView.Stamp"/>). A document without a
/// tick is not exported. When the export of a document ends open (files published, log not up to date, <c>EXP020</c>) or its outcome is
/// unknown, the batch stops at once and leaves every document after it untouched.
/// </summary>
public sealed class BatchExportPresenter(IDocumentExporter exporter, string tenantId, IReadOnlyList<BatchDocument> documents, DateOnly? presentationDate)
{
    private readonly List<BatchItem> items = [.. documents.Select(document => new BatchItem(document))];
    private volatile bool stopRequested;

    /// <summary>Gets a value indicating whether the batch holds the documents the user selected, not every one that is „bereit“.</summary>
    public bool SelectedOnly { get; init; }

    /// <summary>Gets the title of the dialog.</summary>
    public string Title => DesktopText.Get(SelectedOnly ? "Batch_TitleSelected" : "Batch_Title");

    /// <summary>Gets where the dialog stands.</summary>
    public BatchPhase Phase { get; private set; } = BatchPhase.Loading;

    /// <summary>Gets the documents in the order they are exported.</summary>
    public IReadOnlyList<BatchItem> Items => items;

    /// <summary>Gets the number of documents reviewed so far, for the progress of <see cref="BatchPhase.Loading"/>.</summary>
    public int Reviewed { get; private set; }

    /// <summary>Gets the number of documents that are to be reviewed.</summary>
    public int ToReview => items.Count(IsReviewable);

    /// <summary>Gets a value indicating whether the batch stopped before its end because of an open export or an unknown outcome.</summary>
    public bool Stopped { get; private set; }

    /// <summary>Gets the number of documents exported if the batch is released now.</summary>
    public int ExportCount => items.Count(item => item.WillBeExported);

    /// <summary>Gets a value indicating whether the main button „Alle freigegebenen exportieren“ is active: at least one document would be exported.</summary>
    public bool CanRelease => Phase == BatchPhase.Review && ExportCount > 0;

    /// <summary>Gets a value indicating whether a document is blocked by an open export, so that „Offene Exporte klären“ is offered.</summary>
    public bool OpenExportsToClear => items.Any(item => item.BlockedByOpenExport || item.End is BatchEnd.Open or BatchEnd.Unknown);

    /// <summary>Gets the line under the table that says what is missing; empty if nothing.</summary>
    public string Hint
    {
        get
        {
            if (Phase != BatchPhase.Review)
            {
                return string.Empty;
            }

            if (ExportCount == 0)
            {
                return DesktopText.Get(items.Any(item => item.Decision is BatchDecision.WarningsUnseen or BatchDecision.DuplicateUnseen)
                    ? "Batch_TickWarnings"
                    : "Batch_NothingToExport");
            }

            var unticked = items.Count(item => item.Decision is BatchDecision.WarningsUnseen or BatchDecision.DuplicateUnseen);
            return unticked == 0 ? string.Empty : DesktopText.Format("Batch_UntickedSkipped", unticked);
        }
    }

    /// <summary>Gets what the table shows, one line per document.</summary>
    public IReadOnlyList<BatchRow> Rows => [.. items.Select(RowOf)];

    /// <summary>Gets the one line over the result: how many documents ended how.</summary>
    public string Summary
    {
        get
        {
            var created = items.Count(item => item.End == BatchEnd.Created);
            var open = items.Count(item => item.End is BatchEnd.Open or BatchEnd.Unknown);
            var skipped = items.Count(item => item.End is BatchEnd.Skipped or BatchEnd.NotCreated or BatchEnd.Changed);
            var untouched = items.Count(item => item.End == BatchEnd.Stopped);
            var text = DesktopText.Format("Batch_Summary", created, skipped);
            if (open > 0)
            {
                text += " " + DesktopText.Format("Batch_SummaryOpen", open);
            }

            return untouched > 0 ? text + " " + DesktopText.Format("Batch_SummaryStopped", untouched) : text;
        }
    }

    /// <summary>Ticks or clears the box „Warnungen gesehen“ of a document. A document without such warnings, or after the review, is not changed.</summary>
    /// <param name="entryId">The <see cref="BatchDocument.EntryId"/>.</param>
    /// <param name="value">Whether the user has seen the warnings and exports anyway.</param>
    public void SetWarningsSeen(int entryId, bool value)
    {
        if (Phase == BatchPhase.Review && Find(entryId) is { Warnings.Count: > 0 } item)
        {
            item.WarningsSeen = value;
        }
    }

    /// <summary>Ticks or clears the box „bewusst noch einmal“ of a document whose invoice was exported before.</summary>
    /// <param name="entryId">The <see cref="BatchDocument.EntryId"/>.</param>
    /// <param name="value">Whether the user means to export the invoice again.</param>
    public void SetDuplicateSeen(int entryId, bool value)
    {
        if (Phase == BatchPhase.Review && Find(entryId) is { Duplicates.Count: > 0 } item)
        {
            item.DuplicateSeen = value;
        }
    }

    /// <summary>Asks the batch to stop before the next document; the document being exported is finished first.</summary>
    public void RequestStop() => stopRequested = true;

    /// <summary>Reviews the documents one after the other. A review that fails marks only that document.</summary>
    /// <param name="progress">Called after every review.</param>
    /// <param name="cancellationToken">Cancels the reviews.</param>
    public async Task LoadAsync(Action? progress, CancellationToken cancellationToken)
    {
        Phase = BatchPhase.Loading;
        Reviewed = 0;
        foreach (var item in items.Where(IsReviewable))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                item.Review = await exporter.ReviewAsync(tenantId, item.Document.Path, item.Document.Manual, presentationDate, cancellationToken).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
#pragma warning disable CA1031 // Whatever goes wrong with the review of one document marks that document, not the others.
            catch (Exception)
#pragma warning restore CA1031
            {
                item.Review = new ExportReviewView { Problem = DesktopText.Get("Export_ReviewFailed") };
            }

            Reviewed++;
            progress?.Invoke();
        }

        Phase = BatchPhase.Review;
    }

    /// <summary>
    /// Exports the documents that are to be exported, one after the other. Only the first call does anything. A document that ends open or
    /// unknown stops the batch: the rest stays untouched and is marked as such.
    /// </summary>
    /// <param name="finished">Called after every document, with its item.</param>
    /// <param name="cancellationToken">Stops the batch before the next document; a document being exported is not interrupted.</param>
    public async Task ReleaseAsync(Action<BatchItem>? finished, CancellationToken cancellationToken)
    {
        if (!CanRelease)
        {
            return;
        }

        Phase = BatchPhase.Running;
        try
        {
            foreach (var item in items)
            {
                if (!item.WillBeExported)
                {
                    item.End = BatchEnd.Skipped;
                    finished?.Invoke(item);
                    continue;
                }

                if (Stopped || stopRequested || cancellationToken.IsCancellationRequested)
                {
                    item.End = BatchEnd.Stopped;
                    finished?.Invoke(item);
                    continue;
                }

                await ExportOneAsync(item).ConfigureAwait(true);
                finished?.Invoke(item);
            }
        }
        finally
        {
            Phase = BatchPhase.Done;
        }
    }

    private async Task ExportOneAsync(BatchItem item)
    {
        ExportResultView result;
        try
        {
            // Not cancelled in the middle: the files of a document are written all or not at all, and the log is part of it.
            result = await exporter.ExportAsync(
                tenantId, item.Document.Path, item.Document.Manual, presentationDate, item.Review!.Stamp, CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // An unexpected failure: whether files were written is not known, so the batch stops here and says so.
        catch (Exception)
#pragma warning restore CA1031
        {
            item.End = BatchEnd.Unknown;
            Stopped = true;
            return;
        }

        item.Result = result;
        item.End = result.Kind switch
        {
            ExportResultKind.Created => BatchEnd.Created,
            ExportResultKind.Open => BatchEnd.Open,
            ExportResultKind.Changed => BatchEnd.Changed,
            _ => BatchEnd.NotCreated,
        };
        Stopped |= item.End == BatchEnd.Open;
    }

    private BatchItem? Find(int entryId) => items.Find(item => item.Document.EntryId == entryId);

    private static bool IsReviewable(BatchItem item) => item.Document.Status is DocumentStatus.Ready or DocumentStatus.Review;

    private BatchRow RowOf(BatchItem item)
    {
        var declarations = item.Review?.Declarations ?? [];
        string Value(string key)
        {
            // One value if all declarations agree; otherwise one per declaration, in their order, so that every column can be read across.
            var values = declarations.Select(declaration => LineOf(declaration, key)).ToList();
            return values.Distinct().Count() == 1 ? values[0] : string.Join(" / ", values.Select(value => value.Length > 0 ? value : "–"));
        }

        var (outcome, reason) = Outcome(item);
        return new BatchRow(
            item.Document.EntryId,
            item.Document.FileName,
            Value("Export_Invoices"),
            Value("Export_Recipient"),
            Value("Export_Destination"),
            Value("Export_Value"),
            Value("Export_Packages"),
            Value("Export_LoadCarriers"),
            Value("Export_GrossMass"),
            Value("Export_Preference"),
            outcome,
            reason);
    }

    private static string LineOf(DeclarationSummary declaration, string key) =>
        declaration.Lines.FirstOrDefault(line => line.Label == DesktopText.Get(key))?.Value ?? string.Empty;

    private static IEnumerable<string> InvoicesOf(BatchItem item) =>
        (item.Review?.Declarations ?? []).SelectMany(declaration => LineOf(declaration, "Export_Invoices").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    // The most likely change is the batch itself: the same invoice stood in an earlier document of it.
    private string ChangedReason(BatchItem item)
    {
        var own = InvoicesOf(item).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var twin = items.TakeWhile(other => other != item).FirstOrDefault(other => other.End == BatchEnd.Created && InvoicesOf(other).Any(own.Contains));
        return twin is null
            ? DesktopText.Get("Batch_ChangedReason")
            : DesktopText.Format("Batch_SameInvoiceReason", InvoicesOf(twin).First(own.Contains), twin.Document.FileName);
    }

    // Symbol, word and reason: never colour alone. Before the run it says what will happen, afterwards what happened.
    private (string Outcome, string Reason) Outcome(BatchItem item)
    {
        string Line(string symbolKey, string wordKey) => DesktopText.Format("Documents_StatusText", DesktopText.Get(symbolKey), DesktopText.Get(wordKey));
        var skipped = Line("Symbol_Problem", "Batch_Skipped");
        var untouched = Line("Documents_SymbolWaiting", "Batch_Untouched");
        return (Phase is BatchPhase.Done or BatchPhase.Running) && item.End != BatchEnd.Waiting
            ? item.End switch
            {
                BatchEnd.Created => (Line("Documents_SymbolReady", "Batch_Created"), string.Empty),
                BatchEnd.Open => (Line("Documents_SymbolExportOpen", "Batch_Open"), DesktopText.Get("Export_FollowUpFailed")),
                BatchEnd.Unknown => (Line("Documents_SymbolExportOpen", "Batch_Unknown"), DesktopText.Get("Batch_UnknownReason")),
                BatchEnd.NotCreated => (skipped, item.Result is { Details.Count: > 0 } failed ? failed.Details[0] : DesktopText.Get("Export_NotCreated")),
                BatchEnd.Changed => (skipped, ChangedReason(item)),
                BatchEnd.Stopped => (untouched, DesktopText.Get("Batch_StoppedReason")),
                _ => (skipped, SkipReason(item)),
            }
            : item.WillBeExported
                ? (Line("Documents_SymbolReady", "Batch_WillExport"), string.Empty)
                : (skipped, SkipReason(item));
    }

    private static string SkipReason(BatchItem item) => item.Decision switch
    {
        BatchDecision.NotReady => item.Document.Status switch
        {
            DocumentStatus.DataMissing => DesktopText.Get("Documents_StatusDataMissing"),
            DocumentStatus.Unreadable => DesktopText.Get("Documents_StatusUnreadable"),
            DocumentStatus.NotChecked => DesktopText.Get("Documents_StatusNotChecked"),
            _ => DesktopText.Get("Batch_NotCheckedYet"),
        },
        BatchDecision.ReviewFailed => item.Review?.Problem ?? DesktopText.Get("Export_ReviewFailed"),
        BatchDecision.Blocked => item.BlockedByOpenExport ? DesktopText.Get("Batch_OpenExportBlocks") : DesktopText.Get("Batch_ErrorBlocks"),
        BatchDecision.WarningsUnseen => DesktopText.Get("Batch_WarningsUnseen"),
        BatchDecision.DuplicateUnseen => DesktopText.Get("Batch_DuplicateUnseen"),
        _ => string.Empty,
    };
}

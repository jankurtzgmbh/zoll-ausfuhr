using System.Globalization;
using ZollAusfuhr.Desktop.Presentation.Dialogs;
using ZollAusfuhr.Desktop.Presentation.Export;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Desktop.Presentation.History;

/// <summary>Where the window „Verlauf“ stands.</summary>
public enum HistoryPhase
{
    /// <summary>The log is being read.</summary>
    Loading = 0,

    /// <summary>The list is shown.</summary>
    Ready = 1,
}

/// <summary>
/// The logic of the window „Verlauf“: every declaration of the export log of the tenant with its state (erzeugt, Export offen, abgeschlossen,
/// nicht in Z-ATLAS, zurückgenommen), the search by invoice number, delivery note, country, user or file name, the filter by state and
/// period, the details of the chosen declaration and where its files are. The one thing it enters is that a declaration „erzeugt“ is not in
/// Z-ATLAS (refused there), after a confirmation. The form only shows it.
/// </summary>
public sealed class HistoryPresenter(IExportHistory history, string tenantId, string initialSearch = "")
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private readonly List<string> notImported = [];
    private IReadOnlyList<HistoryRow> all = [];
    private IReadOnlyList<HistoryRow> shown = [];
    private HistoryRow? selected;
    private HistoryState? stateFilter;
    private DateOnly? periodFrom;
    private DateOnly? periodUntil;
    private int filesRun;
    private int loadRun;

    /// <summary>Gets where the window stands.</summary>
    public HistoryPhase Phase { get; private set; } = HistoryPhase.Loading;

    /// <summary>Gets why the list cannot be shown; <see langword="null"/> if it can.</summary>
    public string? Problem { get; private set; }

    /// <summary>Gets what could not be read and was left out of the list; empty if everything was read.</summary>
    public IReadOnlyList<string> LogProblems { get; private set; } = [];

    /// <summary>Gets the words to look for; they start as the search the window was opened with.</summary>
    public string Search { get; private set; } = initialSearch.Trim();

    /// <summary>Gets the declarations that match the search and the filters, newest first.</summary>
    public IReadOnlyList<HistoryRow> Rows => shown;

    /// <summary>Gets the chosen declaration; <see langword="null"/> if none is chosen.</summary>
    public HistoryRow? Selected => selected;

    /// <summary>Gets the files of the chosen declaration; empty until they are looked up and if none is chosen.</summary>
    public IReadOnlyList<HistoryFileRow> Files { get; private set; } = [];

    /// <summary>Gets a value indicating whether a filter or a search narrows the list.</summary>
    public bool IsFiltered => Search.Length > 0 || stateFilter is not null || periodFrom is not null || periodUntil is not null;

    /// <summary>Gets the line above the list: how many declarations there are and in which state (all of the log, not only the ones shown).</summary>
    public string Overview
    {
        get
        {
            if (Phase == HistoryPhase.Loading)
            {
                return DesktopText.Get("History_Loading");
            }

            if (Problem is not null)
            {
                return string.Empty;
            }

            if (all.Count == 0)
            {
                return DesktopText.Get("History_None");
            }

            var parts = Enum.GetValues<HistoryState>()
                .Select(state => (State: state, Count: all.Count(row => row.State == state)))
                .Where(item => item.Count > 0)
                .Select(item => DesktopText.Format("History_OverviewPart", item.Count, ExportHistoryAdapter.StateText(item.State)));
            return DesktopText.Format("History_Overview", all.Count, string.Join(", ", parts));
        }
    }

    /// <summary>Gets the line under the filters: how many of the declarations match; empty if nothing narrows the list or nothing is shown yet.</summary>
    public string Matching => Phase != HistoryPhase.Ready || Problem is not null || all.Count == 0
        ? string.Empty
        : shown.Count == 0
            ? DesktopText.Get("History_NoMatch")
            : IsFiltered ? DesktopText.Format("History_Matching", shown.Count, all.Count) : string.Empty;

    /// <summary>Gets the sentence about what was left out of the log (a damaged last line), or empty.</summary>
    public string LogNotice => LogProblems.Count == 0 ? string.Empty : DesktopText.Format("History_LogNotice", string.Join(" ", LogProblems));

    /// <summary>Gets the details of the chosen declaration as label and value; empty if none is chosen.</summary>
    public IReadOnlyList<SummaryLine> Details
    {
        get
        {
            if (selected is null)
            {
                return [];
            }

            var entry = selected.Source;
            var lines = new List<SummaryLine>
            {
                new(DesktopText.Get("History_DetailState"), selected.StateText),
                new(DesktopText.Get("History_DetailInvoices"), selected.Invoices),
            };
            if (entry.DeliveryNoteReference.Length > 0)
            {
                lines.Add(new SummaryLine(DesktopText.Get("History_DetailDeliveryNote"), entry.DeliveryNoteReference));
            }

            lines.Add(new SummaryLine(DesktopText.Get("History_DetailDestination"), entry.Destination));
            lines.Add(new SummaryLine(DesktopText.Get("History_DetailValue"), selected.ValueText));
            lines.Add(new SummaryLine(DesktopText.Get("History_DetailMass"), string.Create(German, $"{entry.GrossMassKilograms:N3} kg")));
            lines.Add(new SummaryLine(DesktopText.Get("History_DetailBy"), ByOn(selected.Export)));
            if (!ReferenceEquals(entry, selected.Export))
            {
                lines.Add(new SummaryLine(DesktopText.Get("History_DetailClearedBy"), ByOn(entry)));
            }

            if (entry.Rates.Count > 0)
            {
                var rates = entry.Rates.Select(rate => DesktopText.Format(
                    "History_Rate",
                    rate.Currency,
                    rate.UnitsPerEuro.ToString("0.####", German),
                    rate.ValidFrom.ToString("d", German),
                    rate.ValidTo.ToString("d", German)));
                lines.Add(new SummaryLine(DesktopText.Get("History_DetailRates"), string.Join("; ", rates)));
            }

            foreach (var warning in entry.AcceptedWarningDetails)
            {
                lines.Add(new SummaryLine(
                    DesktopText.Get("History_DetailWarning"),
                    DesktopText.Format("History_Warning", warning.Code, string.Join(", ", warning.InvoiceNumbers), warning.Text)));
            }

            // Lines written before the texts were logged name the codes only.
            if (entry.AcceptedWarningDetails.Count == 0 && entry.AcceptedWarnings.Count > 0)
            {
                lines.Add(new SummaryLine(DesktopText.Get("History_DetailWarnings"), string.Join(", ", entry.AcceptedWarnings)));
            }

            if (entry.EmbeddedFonts.Count > 0)
            {
                lines.Add(new SummaryLine(DesktopText.Get("History_DetailFonts"), string.Join(", ", entry.EmbeddedFonts)));
            }

            return lines;
        }
    }

    /// <summary>Gets the sentence that says what the state means and what can be done; empty if none is chosen.</summary>
    public string StateHint => selected is null
        ? string.Empty
        : DesktopText.Get(selected.State switch
        {
            HistoryState.Open => "History_HintOpen",
            HistoryState.Completed => "History_HintCompleted",
            HistoryState.NotImported => "History_HintNotImported",
            HistoryState.RolledBack => "History_HintRolledBack",
            _ => "History_HintCreated",
        }) + MarkHint;

    // Says how to enter a refused declaration, or why it is not possible (yet); nothing until the file was looked up.
    private string MarkHint => !OffersNotImported || DeclarationFile is not { } file
        ? string.Empty
        : " " + DesktopText.Get(file.Presence switch
        {
            HistoryFilePresence.Absent => "History_HintCreatedGone",
            HistoryFilePresence.Present => "History_HintCreatedWaiting",
            _ => "History_HintCreatedUnknown",
        });

    private HistoryFileRow? DeclarationFile => Files.FirstOrDefault(file => file.Label == DesktopText.Get("History_FileDeclaration"));

    /// <summary>Gets a value indicating whether an entry is being written to the export log.</summary>
    public bool IsMarking { get; private set; }

    /// <summary>Gets the sentence about the last entry (what was entered, or why nothing was); empty before the first.</summary>
    public string Notice { get; private set; } = string.Empty;

    /// <summary>Gets the invoice numbers entered as not in Z-ATLAS since the window was opened.</summary>
    public IReadOnlyList<string> NotImported => notImported;

    /// <summary>Gets a value indicating whether „Nicht in Z-ATLAS“ is shown: the chosen declaration is „erzeugt“ (a line from before the export had an identifier cannot be cleared).</summary>
    public bool OffersNotImported => selected is { State: HistoryState.Created } && selected.Source.OperationId.Length > 0;

    /// <summary>Gets a value indicating whether „Nicht in Z-ATLAS“ is possible: the declaration file is proven gone from the output folder.</summary>
    public bool CanMarkNotImported => Phase == HistoryPhase.Ready && !IsMarking && OffersNotImported
        && DeclarationFile is { Presence: HistoryFilePresence.Absent };

    /// <summary>Gets a value indicating whether „Offene Exporte klären …“ is offered: the chosen declaration is an open export.</summary>
    public bool CanClearOpen => selected is { State: HistoryState.Open };

    /// <summary>Gets the file that „Ordner öffnen“ shows: the declaration file if its folder can be reached, otherwise another file; <see langword="null"/> if none can.</summary>
    public HistoryFileRow? FolderFile => Files.FirstOrDefault(file => file.Folder is not null && file.Presence != HistoryFilePresence.Unknown);

    /// <summary>Gets the corrected invoice if it is still there (what „Korrigierte Rechnung öffnen“ opens); otherwise <see langword="null"/>.</summary>
    public HistoryFileRow? InvoiceFile => Files.FirstOrDefault(file => file.Presence == HistoryFilePresence.Present && file.Path is not null
        && file.Label == DesktopText.Get("History_FileInvoice") && file.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase));

    /// <summary>Reads the log and applies the search and the filters again; the chosen declaration stays chosen if it is still in the list.</summary>
    /// <param name="cancellationToken">Cancels the reading.</param>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var run = ++loadRun;
        Phase = HistoryPhase.Loading;
        var view = await history.ListAsync(tenantId, cancellationToken).ConfigureAwait(true);
        if (run != loadRun)
        {
            // Read again in the meantime: the later reading knows more.
            return;
        }

        Problem = view.Problem;
        LogProblems = view.Problems;
        all = view.Rows;
        Phase = HistoryPhase.Ready;
        Apply();
        if (selected is not null)
        {
            await LookUpFilesAsync(cancellationToken).ConfigureAwait(true);
        }
    }

    /// <summary>Sets the words to look for. A declaration matches if every word is part of its invoice numbers, delivery notes, country, user, file names or state (case ignored).</summary>
    /// <param name="text">The words, separated by blanks.</param>
    public void SetSearch(string text)
    {
        Search = (text ?? string.Empty).Trim();
        Apply();
    }

    /// <summary>Sets the state to show.</summary>
    /// <param name="state">The state; <see langword="null"/> for all.</param>
    public void SetState(HistoryState? state)
    {
        stateFilter = state;
        Apply();
    }

    /// <summary>Sets the period to show, by the day of the export. A day is included.</summary>
    /// <param name="fromDay">The first day; <see langword="null"/> for no limit.</param>
    /// <param name="untilDay">The last day; <see langword="null"/> for no limit.</param>
    public void SetPeriod(DateOnly? fromDay, DateOnly? untilDay)
    {
        periodFrom = fromDay;
        periodUntil = untilDay;
        Apply();
    }

    /// <summary>Removes the search and every filter.</summary>
    public void ClearFilters()
    {
        Search = string.Empty;
        stateFilter = null;
        periodFrom = null;
        periodUntil = null;
        Apply();
    }

    /// <summary>Chooses a declaration of the list; anything that is not in the list clears the choice. The files are looked up with <see cref="LookUpFilesAsync"/>.</summary>
    /// <param name="index">The position in <see cref="Rows"/>.</param>
    public void Select(int index)
    {
        selected = index >= 0 && index < shown.Count ? shown[index] : null;
        Files = [];
        filesRun++;
    }

    /// <summary>Looks up where the files of the chosen declaration are. A reply for a declaration that is no longer chosen is dropped.</summary>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async Task LookUpFilesAsync(CancellationToken cancellationToken)
    {
        var row = selected;
        if (row is null)
        {
            Files = [];
            return;
        }

        var run = ++filesRun;
        IReadOnlyList<HistoryFileRow> files;
        try
        {
            files = await history.FilesAsync(tenantId, row, cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
#pragma warning disable CA1031 // The files are only a help: without them the details are still right.
        catch (Exception)
#pragma warning restore CA1031
        {
            files = [];
        }

        if (run == filesRun && ReferenceEquals(row, selected))
        {
            Files = files;
        }
    }

    /// <summary>Gets the question asked before „Nicht in Z-ATLAS“ is entered.</summary>
    /// <returns>The confirmation, or <see langword="null"/> if it is not possible now.</returns>
    public ConfirmContent? NotImportedConfirmation() => !CanMarkNotImported
        ? null
        : new ConfirmContent
        {
            Caption = DesktopText.Get("App_Name"),
            Heading = DesktopText.Format("OpenExports_ConfirmNotImported", selected!.Invoices),
            Text = DesktopText.Get("OpenExports_ConfirmNotImportedText"),
            ConfirmButton = DesktopText.Get("OpenExports_NotImported"),
            CancelButton = DesktopText.Get("Common_Cancel"),
        };

    /// <summary>Enters that the chosen declaration is not in Z-ATLAS. The caller reads the log again afterwards: it decides which state holds.</summary>
    /// <param name="cancellationToken">Cancels before anything is entered.</param>
    /// <returns>Whether it was entered.</returns>
    public async Task<bool> MarkNotImportedAsync(CancellationToken cancellationToken)
    {
        if (!CanMarkNotImported || selected is not { } row)
        {
            return false;
        }

        IsMarking = true;
        HistoryMarking result;
        try
        {
            result = await history.MarkNotImportedAsync(tenantId, row, cancellationToken).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
#pragma warning disable CA1031 // Whether the entry was written is not known: the list is read again and says.
        catch (Exception)
#pragma warning restore CA1031
        {
            result = new HistoryMarking(false, DesktopText.Get("History_MarkFailed"));
        }
        finally
        {
            IsMarking = false;
        }

        Notice = result.Message;
        if (result.Marked)
        {
            notImported.AddRange(row.Source.InvoiceNumbers);
        }

        return result.Marked;
    }

    private void Apply()
    {
        var words = Search.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        shown = [.. all
            .Where(row => stateFilter is null || row.State == stateFilter)
            .Where(row => periodFrom is null || DateOnly.FromDateTime(row.When.DateTime) >= periodFrom)
            .Where(row => periodUntil is null || DateOnly.FromDateTime(row.When.DateTime) <= periodUntil)
            .Where(row => words.Length == 0 || Matches(row, words))
            .OrderByDescending(row => row.When)];
        if (selected is not null)
        {
            selected = shown.FirstOrDefault(row => Same(row, selected));
            if (selected is null)
            {
                Files = [];
            }
        }
    }

    private static string ByOn(ExportLogEntry line) =>
        DesktopText.Format("History_ByOn", line.User, line.Machine, line.ApplicationVersion, line.Timestamp.DateTime.ToString("g", German));

    private static bool Matches(HistoryRow row, string[] words)
    {
        var entry = row.Source;
        var haystack = string.Join(
            '\n',
            [.. entry.InvoiceNumbers, entry.DeliveryNoteReference, entry.Destination, entry.User, row.User, entry.FileName, entry.InvoiceFileName, entry.ArchiveFileName, row.StateText]);
        return words.All(word => haystack.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    // A declaration keeps its identity when its state changes (a later line): the export that wrote it and the file name; lines from before the
    // identifier was logged have only their invoices and time.
    private static bool Same(HistoryRow a, HistoryRow b) => a.Source.OperationId.Length > 0 && b.Source.OperationId.Length > 0
        ? string.Equals(a.Source.OperationId, b.Source.OperationId, StringComparison.Ordinal) && string.Equals(a.Source.FileName, b.Source.FileName, StringComparison.Ordinal)
        : a.Source.Timestamp == b.Source.Timestamp && string.Equals(a.Source.FileName, b.Source.FileName, StringComparison.Ordinal);
}

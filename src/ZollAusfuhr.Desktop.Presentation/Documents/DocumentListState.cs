namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>Everything the document list and its status line show, as text. The form only lays it out.</summary>
public sealed record DocumentListState
{
    /// <summary>Gets the lines of the list.</summary>
    public IReadOnlyList<DocumentRow> Rows { get; init; } = [];

    /// <summary>Gets the number of documents (PDF files), not of lines.</summary>
    public int DocumentCount { get; init; }

    /// <summary>Gets the line for the status bar, for example „3 Dokumente · 1 bereit · 1 prüfen · 1 Daten fehlen“. Empty without documents.</summary>
    public string Summary { get; init; } = string.Empty;

    /// <summary>Gets whether documents are being checked (the progress bar and „Abbrechen“ are shown).</summary>
    public bool IsChecking { get; init; }

    /// <summary>Gets the progress text, for example „Prüfe Dokument 2 von 5 …“. Empty while nothing is checked.</summary>
    public string ProgressText { get; init; } = string.Empty;

    /// <summary>Gets how many documents of the current run are done.</summary>
    public int ProgressValue { get; init; }

    /// <summary>Gets how many documents the current run has.</summary>
    public int ProgressMax { get; init; }

    /// <summary>Gets a note about the last adding, for example that files were skipped. Empty if there is none.</summary>
    public string Notice { get; init; } = string.Empty;
}

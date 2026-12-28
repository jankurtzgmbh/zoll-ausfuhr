using ZollAusfuhr.Desktop.Presentation.Details;

namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>One finding in the export dialog. A warning is accepted on its own; an error blocks the export.</summary>
/// <param name="Id">The position of the finding in <see cref="ExportReviewView.Findings"/>.</param>
/// <param name="Level">How serious it is.</param>
/// <param name="Symbol">The symbol; it always comes with <paramref name="Word"/>.</param>
/// <param name="Word">Fehler, Warnung or Hinweis.</param>
/// <param name="Code">The code, e.g. <c>EXP013</c>.</param>
/// <param name="Text">The German text, with the suggestion if there is one.</param>
public sealed record ExportFinding(int Id, FindingLevel Level, string Symbol, string Word, string Code, string Text)
{
    /// <summary>Gets the invoice number the finding is about, if it <see cref="NamesEarlierExport"/>: the first invoice exported before; empty for any other finding.</summary>
    public string Subject { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the finding says that an invoice was exported before (<c>EXP013</c>, or <c>EXP025</c> if that export was entered as not in Z-ATLAS).</summary>
    public bool NamesEarlierExport => IsEarlierExport(Code);

    /// <summary>Tells whether a code says that an invoice was exported before; its first argument names the invoices.</summary>
    /// <param name="code">The code of a finding.</param>
    /// <returns><see langword="true"/> for <c>EXP013</c> and <c>EXP025</c>.</returns>
    public static bool IsEarlierExport(string code) => code is "EXP013" or "EXP025";
}

/// <summary>One line of the summary: a label and its value.</summary>
/// <param name="Label">What the value is, e.g. „Empfänger“.</param>
/// <param name="Value">The value as shown.</param>
public sealed record SummaryLine(string Label, string Value);

/// <summary>What one declaration of the document would contain.</summary>
/// <param name="Title">„Anmeldung 1: R-1001“ for a document with several declarations; empty for a single one.</param>
/// <param name="Lines">The lines of the summary.</param>
public sealed record DeclarationSummary(string Title, IReadOnlyList<SummaryLine> Lines);

/// <summary>What the export dialog shows before the export is released.</summary>
public sealed record ExportReviewView
{
    /// <summary>Gets why nothing can be shown (the document cannot be read, the tenant is busy …); <see langword="null"/> if the review was made.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets all findings, errors first, then warnings, then notes.</summary>
    public IReadOnlyList<ExportFinding> Findings { get; init; } = [];

    /// <summary>Gets the declarations of the export; empty if an error blocks it.</summary>
    public IReadOnlyList<DeclarationSummary> Declarations { get; init; } = [];

    /// <summary>Gets what would be corrected on the invoice file, in words; empty if nothing.</summary>
    public IReadOnlyList<string> Corrections { get; init; } = [];

    /// <summary>Gets the stamp of what the export writes (Prüfstand); the release hands it back to the export, which writes only that.</summary>
    public string Stamp { get; init; } = string.Empty;

    /// <summary>Gets the presentation date the review was made with (chosen, or proposed when it was made), for a preview of the same export; <see langword="null"/> if it is blocked.</summary>
    public DateOnly? PresentationDate { get; init; }

    /// <summary>Gets a value indicating whether an error blocks the export.</summary>
    public bool IsBlocked => Problem is not null || Findings.Any(finding => finding.Level == FindingLevel.Error) || Declarations.Count == 0;
}

/// <summary>How an export ended.</summary>
public enum ExportResultKind
{
    /// <summary>Files were written and the log is up to date: „erzeugt“.</summary>
    Created = 0,

    /// <summary>Nothing was written: the document is blocked, a warning was not accepted, or writing failed and everything was taken back.</summary>
    NotCreated = 1,

    /// <summary>Files are published, but the log or the memory is not up to date, or taking back failed: „offen“. The export must not be repeated.</summary>
    Open = 2,

    /// <summary>
    /// Nothing was written: the export would no longer write what the released review showed (document, settings, date, rate or warnings changed
    /// in between). The dialog shows the new review, to be checked again.
    /// </summary>
    Changed = 3,
}

/// <summary>A file the export wrote.</summary>
/// <param name="Name">The file name without the folder.</param>
/// <param name="Path">The full path.</param>
public sealed record ExportedFile(string Name, string Path);

/// <summary>What the dialog shows after the export.</summary>
public sealed record ExportResultView
{
    /// <summary>Gets how the export ended.</summary>
    public ExportResultKind Kind { get; init; }

    /// <summary>Gets the headline, e.g. „Export erzeugt“ or „Nachverarbeitung fehlgeschlagen – nicht erneut exportieren“.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Gets the lines under the headline: errors of the follow-up, the reason for no export.</summary>
    public IReadOnlyList<string> Details { get; init; } = [];

    /// <summary>Gets the files that were written: the corrected invoice first, then the archive copies and the declaration files.</summary>
    public IReadOnlyList<ExportedFile> Files { get; init; } = [];

    /// <summary>Gets the folder of the declaration files for „Ordner öffnen“; empty if nothing was written.</summary>
    public string Folder { get; init; } = string.Empty;
}

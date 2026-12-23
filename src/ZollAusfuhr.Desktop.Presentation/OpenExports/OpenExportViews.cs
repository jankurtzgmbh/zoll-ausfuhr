using ZollAusfuhr.Application.Declarations;

namespace ZollAusfuhr.Desktop.Presentation.OpenExports;

/// <summary>Where the declaration file of an open export is.</summary>
public enum OpenExportFile
{
    /// <summary>The file is not in the output folder any more: the customs software may have picked it up.</summary>
    Gone = 0,

    /// <summary>The file is still in the output folder: it is published and waits for the customs software.</summary>
    Waiting = 1,

    /// <summary>The output folder cannot be reached: it is not known whether the file is still there.</summary>
    Unknown = 2,

    /// <summary>The output folder is on a server that the settings do not name, so it was not looked at.</summary>
    ForeignServer = 3,
}

/// <summary>One open export in the list: an export that began and never ended.</summary>
/// <param name="Invoices">The invoice numbers of the declaration, separated by commas.</param>
/// <param name="Started">When and by whom it began, as shown.</param>
/// <param name="FileName">The name of the declaration file.</param>
/// <param name="File">Whether the file is still in the output folder.</param>
/// <param name="FileText">What <paramref name="File"/> means, in words (never by a symbol alone).</param>
/// <param name="Source">The open export of the core; clearing hands it back so that exactly this export is cleared.</param>
public sealed record OpenExportRow(string Invoices, string Started, string FileName, OpenExportFile File, string FileText, OpenExport Source);

/// <summary>The open exports of a tenant as the dialog shows them.</summary>
public sealed record OpenExportsView
{
    /// <summary>Gets why nothing can be shown (the log cannot be read); <see langword="null"/> if the list was made.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets the open exports, oldest first.</summary>
    public IReadOnlyList<OpenExportRow> Rows { get; init; } = [];

    /// <summary>Gets the sentence about what could not be read of the log and was left out; empty if everything was read.</summary>
    public string LogNotice { get; init; } = string.Empty;
}

/// <summary>What happened when an open export was cleared.</summary>
/// <param name="Cleared">Whether the log now says whether the customs software has the declaration.</param>
/// <param name="Message">The sentence for the user: what was entered, or why nothing was.</param>
public sealed record OpenExportClearing(bool Cleared, string Message);

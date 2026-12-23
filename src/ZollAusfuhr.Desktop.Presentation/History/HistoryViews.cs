using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Desktop.Presentation.History;

/// <summary>
/// Where a declaration stands, in the words of the window. The export log only knows what the application did and what a user entered;
/// whether the customs software imported a file that was never cleared by hand it does not know, and the window does not say.
/// </summary>
public enum HistoryState
{
    /// <summary>„erzeugt“: the files are written and the declaration file was handed to the customs software folder.</summary>
    Created = 0,

    /// <summary>„Export offen“: the export began and never ended; the declaration may or may not be with the customs software.</summary>
    Open = 1,

    /// <summary>„abgeschlossen“: somebody looked in the customs software and entered that it has the declaration.</summary>
    Completed = 2,

    /// <summary>„nicht in Z-ATLAS“: somebody entered that the customs software does not have the declaration (it never arrived or was refused); the invoice can be exported again.</summary>
    NotImported = 3,

    /// <summary>„zurückgenommen“: writing failed and every file was removed again; nothing was published.</summary>
    RolledBack = 4,
}

/// <summary>One declaration in the history.</summary>
/// <param name="When">The time of the export (not of a later clearing).</param>
/// <param name="WhenText">The time as shown (German date and time).</param>
/// <param name="User">The Windows account that exported.</param>
/// <param name="Invoices">The invoice numbers, separated by commas.</param>
/// <param name="Destination">The destination country.</param>
/// <param name="ValueText">The value with its currency, as shown.</param>
/// <param name="State">Where it stands.</param>
/// <param name="StateText">The state as a word (never a symbol alone).</param>
/// <param name="Source">The last line of the declaration in the export log.</param>
public sealed record HistoryRow(
    DateTimeOffset When, string WhenText, string User, string Invoices, string Destination, string ValueText, HistoryState State, string StateText, ExportLogEntry Source)
{
    /// <summary>Gets the line of the export itself: who exported, when and where. Differs from <see cref="Source"/> if the export was cleared by hand.</summary>
    public ExportLogEntry Export { get; init; } = Source;
}

/// <summary>The history of a tenant as the window shows it.</summary>
public sealed record HistoryView
{
    /// <summary>Gets why nothing can be shown (the log cannot be read); <see langword="null"/> if the list was made.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets the declarations, oldest first.</summary>
    public IReadOnlyList<HistoryRow> Rows { get; init; } = [];

    /// <summary>Gets what could not be read and was left out (a damaged last line of the log); empty if everything was read.</summary>
    public IReadOnlyList<string> Problems { get; init; } = [];
}

/// <summary>What happened when a declaration was to be entered as not in the customs software.</summary>
/// <param name="Marked">Whether it was entered.</param>
/// <param name="Message">The sentence for the user: what was entered, or why nothing was.</param>
public sealed record HistoryMarking(bool Marked, string Message);

/// <summary>Whether a file of a declaration is still where it was written.</summary>
public enum HistoryFilePresence
{
    /// <summary>The file is in its folder.</summary>
    Present = 0,

    /// <summary>The folder is reachable and the file is not in it (moved, deleted, or imported or refused by the customs software).</summary>
    Absent = 1,

    /// <summary>The folder cannot be reached: it is not known.</summary>
    Unknown = 2,
}

/// <summary>One file of a declaration, with what the window can do with it.</summary>
/// <param name="Label">Which file: „Anmeldung“, „Korrigierte Rechnung“ or „Archivkopie“.</param>
/// <param name="Name">The file name.</param>
/// <param name="Folder">The folder as a full path; <see langword="null"/> if it cannot be used.</param>
/// <param name="Presence">Whether the file is still there.</param>
/// <param name="PresenceText">What <paramref name="Presence"/> means, in words.</param>
public sealed record HistoryFileRow(string Label, string Name, string? Folder, HistoryFilePresence Presence, string PresenceText)
{
    /// <summary>Gets the full path of the file; <see langword="null"/> if the folder cannot be used or the name is not a plain file name (the log is a file that anybody with access can edit).</summary>
    public string? Path => Folder is null || Name.Length == 0 || Name.IndexOfAny(['\\', '/', ':']) >= 0 || Name is "." or ".."
        ? null
        : Folder.TrimEnd('\\', '/') + "\\" + Name;
}

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>Where a document in the list stands. The words are the ones of the command line (<c>docs/ui-guidelines.md</c> 2).</summary>
public enum DocumentStatus
{
    /// <summary>Waits for its turn to be read and checked.</summary>
    Queued = 0,

    /// <summary>Is being read and checked now.</summary>
    Checking = 1,

    /// <summary>„bereit“: no findings that need attention.</summary>
    Ready = 2,

    /// <summary>„prüfen“: there are warnings.</summary>
    Review = 3,

    /// <summary>„Daten fehlen“: there are errors.</summary>
    DataMissing = 4,

    /// <summary>„nicht lesbar“: the file could not be read as an invoice document.</summary>
    Unreadable = 5,

    /// <summary>„nicht geprüft“: the user cancelled before this document was checked.</summary>
    NotChecked = 6,

    /// <summary>„erzeugt“: the export of this document is done; it is never part of an export again.</summary>
    Exported = 7,

    /// <summary>„Export offen“: files are published but the log is not up to date; the export must not be repeated.</summary>
    ExportOpen = 8,
}

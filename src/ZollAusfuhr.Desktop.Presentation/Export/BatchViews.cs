using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>One document offered to the batch export.</summary>
/// <param name="EntryId">The <see cref="DocumentEntry.Id"/> of the document in the list.</param>
/// <param name="FileName">The file name without the folder.</param>
/// <param name="Path">The full path of the PDF.</param>
/// <param name="Manual">What the user gave by hand for this document.</param>
/// <param name="Status">Where the document stands in the list; only „bereit“ and „prüfen“ are exported.</param>
public sealed record BatchDocument(int EntryId, string FileName, string Path, ManualInput Manual, DocumentStatus Status);

/// <summary>What the batch export does with a document, once it is reviewed and the boxes are ticked.</summary>
public enum BatchDecision
{
    /// <summary>The document is exported.</summary>
    Export = 0,

    /// <summary>The document is not exported: it is not „bereit“ or „prüfen“ (data missing, not readable, still being checked).</summary>
    NotReady = 1,

    /// <summary>The document is not exported: its review could not be made.</summary>
    ReviewFailed = 2,

    /// <summary>The document is not exported: an error of the review blocks it.</summary>
    Blocked = 3,

    /// <summary>The document is not exported: its warnings are not ticked as seen.</summary>
    WarningsUnseen = 4,

    /// <summary>The document is not exported: an invoice of it was exported before and that is not ticked as meant.</summary>
    DuplicateUnseen = 5,
}

/// <summary>How a document of the batch ended.</summary>
public enum BatchEnd
{
    /// <summary>Nothing happened yet: the batch has not run, or has not reached the document.</summary>
    Waiting = 0,

    /// <summary>The document was not exported, as decided before the run (see <see cref="BatchDecision"/>).</summary>
    Skipped = 1,

    /// <summary>The files were written and the log is up to date: „erzeugt“.</summary>
    Created = 2,

    /// <summary>The files are published, but the log is not up to date: „offen“. The batch stopped here.</summary>
    Open = 3,

    /// <summary>Nothing was written: the export failed or was refused and everything was taken back.</summary>
    NotCreated = 4,

    /// <summary>Nothing was written: the export would no longer write what the review showed.</summary>
    Changed = 5,

    /// <summary>The export ended with an unexpected failure; whether files exist is not known. The batch stopped here.</summary>
    Unknown = 6,

    /// <summary>The document was to be exported, but the batch had stopped before it: untouched.</summary>
    Stopped = 7,
}

/// <summary>One line of the table of the batch dialog: a document with what its export would contain.</summary>
/// <param name="EntryId">The <see cref="DocumentEntry.Id"/> of the document.</param>
/// <param name="Document">The file name.</param>
/// <param name="Invoices">The invoice numbers.</param>
/// <param name="Recipient">The consignee.</param>
/// <param name="Destination">The country of destination.</param>
/// <param name="Value">The value of the goods.</param>
/// <param name="Packages">The number of packages (Colli).</param>
/// <param name="LoadCarriers">The number of load carriers.</param>
/// <param name="GrossMass">The gross mass.</param>
/// <param name="Preference">How the preferential origin is proven for the destination (statement, REX, EUR.1 or none).</param>
/// <param name="Outcome">Symbol and word of what happens or happened to the document.</param>
/// <param name="Reason">Why the document is not exported or what went wrong; empty if nothing.</param>
public sealed record BatchRow(
    int EntryId,
    string Document,
    string Invoices,
    string Recipient,
    string Destination,
    string Value,
    string Packages,
    string LoadCarriers,
    string GrossMass,
    string Preference,
    string Outcome,
    string Reason);

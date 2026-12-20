using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Desktop.Presentation.Details;

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>One invoice of a document with its status.</summary>
/// <param name="Number">The invoice number as read.</param>
/// <param name="FirstPage">The page the invoice starts on.</param>
/// <param name="Status">The status of the invoice: ready, review or data missing.</param>
/// <param name="Errors">How many errors belong to this invoice.</param>
/// <param name="Warnings">How many warnings belong to this invoice.</param>
public sealed record InvoiceCheck(string Number, int FirstPage, DocumentStatus Status, int Errors, int Warnings);

/// <summary>What the check of one PDF found. The list shows it; it decides nothing itself.</summary>
public sealed record DocumentCheck
{
    /// <summary>Gets the invoices of the document, in order.</summary>
    public IReadOnlyList<InvoiceCheck> Invoices { get; init; } = [];

    /// <summary>Gets the number of errors of the whole document, also those that belong to no invoice (a skipped one).</summary>
    public int Errors { get; init; }

    /// <summary>Gets the number of warnings of the whole document.</summary>
    public int Warnings { get; init; }

    /// <summary>Gets where the values were read, for the marks in the PDF view; empty if the file could not be read.</summary>
    public IReadOnlyList<SourceMark> Marks { get; init; } = [];

    /// <summary>Gets the size of every page as the reading saw it, in points; the marks are relative to it.</summary>
    public IReadOnlyList<PageSize> Pages { get; init; } = [];

    /// <summary>Gets the values read and the findings of every invoice, for the data panel; empty if the file could not be read.</summary>
    public IReadOnlyList<InvoiceDetails> Details { get; init; } = [];

    /// <summary>Gets the findings that belong to no invoice of the document (for example a skipped section), errors first.</summary>
    public IReadOnlyList<FindingView> DocumentFindings { get; init; } = [];

    /// <summary>Gets what the dialog for the entries by hand needs: what the check lacks and the choices of the tenant; <see langword="null"/> if the file could not be read.</summary>
    public ManualEntryHints? Hints { get; init; }

    /// <summary>Gets why the file could not be read, in German, or <see langword="null"/> if it could.</summary>
    public string? ReadProblem { get; init; }

    /// <summary>Gets the status of the document: the worst status of its invoices; any error counts as „Daten fehlen“.</summary>
    public DocumentStatus Status
    {
        get
        {
            if (ReadProblem is not null)
            {
                return DocumentStatus.Unreadable;
            }

            if (Errors > 0 || Invoices.Count == 0 || Invoices.Any(invoice => invoice.Status == DocumentStatus.DataMissing))
            {
                return DocumentStatus.DataMissing;
            }

            return Warnings > 0 || Invoices.Any(invoice => invoice.Status == DocumentStatus.Review) ? DocumentStatus.Review : DocumentStatus.Ready;
        }
    }
}

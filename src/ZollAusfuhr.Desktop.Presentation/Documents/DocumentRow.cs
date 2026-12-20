namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>One line of the document list: a document, or below it one invoice of a PDF with several invoices.</summary>
public sealed record DocumentRow
{
    /// <summary>Gets the identity of the document (<see cref="DocumentEntry.Id"/>). An invoice line has the one of its document.</summary>
    public required int EntryId { get; init; }

    /// <summary>Gets the position of the document in the list. An invoice line has the one of its document. It changes when a document before it is removed; use <see cref="Key"/> to find a line again.</summary>
    public required int EntryIndex { get; init; }

    /// <summary>Gets the position of the invoice in its document for an invoice line, otherwise <see langword="null"/>.</summary>
    public int? InvoiceIndex { get; init; }

    /// <summary>Gets what identifies this line, however the list changes around it.</summary>
    public RowKey Key => new(EntryId, InvoiceIndex);

    /// <summary>Gets whether this line is an invoice below its document (shown indented).</summary>
    public bool IsInvoice { get; init; }

    /// <summary>Gets the status, which decides the colour of the symbol.</summary>
    public required DocumentStatus Status { get; init; }

    /// <summary>Gets only the symbol of the status. The list shows it in a column of its own, so that all words start at the same edge.</summary>
    public required string Symbol { get; init; }

    /// <summary>Gets only the word of the status, for example „bereit“.</summary>
    public required string StatusWord { get; init; }

    /// <summary>Gets symbol and word of the status, for example „✔ bereit“. Never colour alone.</summary>
    public required string StatusText { get; init; }

    /// <summary>Gets the file name, or the invoice number of an invoice line.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the findings, for example „1 Fehler · 2 Warnungen“.</summary>
    public required string Findings { get; init; }

    /// <summary>Gets the tooltip: the whole path, or the reason a file could not be read.</summary>
    public required string ToolTip { get; init; }
}

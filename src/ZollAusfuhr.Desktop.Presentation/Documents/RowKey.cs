namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>
/// Identifies a line of the document list by its document and, for an invoice line, the invoice, never by its position. New lines of another
/// document (a PDF with several invoices that was just checked) shift the positions but not the keys.
/// </summary>
/// <param name="EntryId">The identity of the document (<see cref="DocumentEntry.Id"/>).</param>
/// <param name="Invoice">The position of the invoice in its document, or <see langword="null"/> for the line of the document itself.</param>
public readonly record struct RowKey(int EntryId, int? Invoice);

using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>
/// The invoices read from one document. A value belongs to the invoice in whose part of the document it is
/// printed: when a document with several invoices prints the totals only once, the last invoice carries them.
/// </summary>
/// <param name="Invoices">The invoices in the order of the document.</param>
/// <param name="Issues">Findings of the extraction; their fields start with <c>invoices[n]</c>.</param>
public sealed record ExtractedDocument(IReadOnlyList<ExtractedInvoice> Invoices, IReadOnlyList<ValidationIssue> Issues);

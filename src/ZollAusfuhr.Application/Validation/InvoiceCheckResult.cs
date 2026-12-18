using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Validation;

/// <summary>The findings for the invoices of one document and the status of every invoice.</summary>
/// <param name="Issues">All findings, the ones of the extraction and the ones of the validation; fields start with <c>invoices[n]</c>.</param>
/// <param name="Statuses">The status of every invoice, in the order of the document.</param>
public sealed record InvoiceCheckResult(IReadOnlyList<ValidationIssue> Issues, IReadOnlyList<InvoiceStatus> Statuses);

using ZollAusfuhr.Application.Extraction;

namespace ZollAusfuhr.Application.Validation;

/// <summary>A document that was read and validated.</summary>
/// <param name="Read">The invoices as read, with the layout and settings that were used.</param>
/// <param name="Check">The findings and the status of every invoice.</param>
public sealed record InvoiceCheckReport(InvoiceReadResult Read, InvoiceCheckResult Check);

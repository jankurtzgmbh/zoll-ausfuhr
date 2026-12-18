using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>The outcome of reading a document for a tenant.</summary>
/// <param name="Layout">The layout profile that was used.</param>
/// <param name="Document">The invoices and findings.</param>
public sealed record InvoiceReadResult(LayoutProfileId Layout, ExtractedDocument Document);

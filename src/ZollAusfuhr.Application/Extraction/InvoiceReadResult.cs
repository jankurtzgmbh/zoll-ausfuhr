using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>The outcome of reading a document for a tenant.</summary>
/// <param name="Layout">The layout profile that was used.</param>
/// <param name="Document">The invoices and findings.</param>
/// <param name="Tenant">The tenant settings that were used; the validation applies the same rules.</param>
/// <param name="Global">The global settings that were used.</param>
public sealed record InvoiceReadResult(LayoutProfileId Layout, ExtractedDocument Document, Tenant Tenant, GlobalSettings Global)
{
    /// <summary>Gets the layout profile that was used; the correction plans with it and reads the corrected file again with it.</summary>
    public LayoutProfile? Profile { get; init; }

    /// <summary>Gets the text of the document as it was read; the correction plans on the same text.</summary>
    public DocumentText? Text { get; init; }
}

using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Currency;

namespace ZollAusfuhr.Application.Validation;

/// <summary>A document that was read and validated.</summary>
/// <param name="Read">The invoices as read, with the layout and settings that were used.</param>
/// <param name="Check">The findings and the status of every invoice.</param>
public sealed record InvoiceCheckReport(InvoiceReadResult Read, InvoiceCheckResult Check)
{
    /// <summary>Gets the converter with the customs exchange rates that were used to check the document; the euro-only converter if every invoice is in euros.</summary>
    public EuroConverter Converter { get; init; } = EuroConverter.EuroOnly;
}

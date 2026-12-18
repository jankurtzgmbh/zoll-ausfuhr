using ZollAusfuhr.Domain.Invoices;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>One invoice read from a document, with the places its values were read from.</summary>
/// <param name="Invoice">The invoice data.</param>
/// <param name="FirstPage">The number of the page on which the invoice starts.</param>
public sealed record ExtractedInvoice(Invoice Invoice, int FirstPage)
{
    /// <summary>Gets the preference statement as printed on the invoice, or <see langword="null"/> if none was found.</summary>
    public string? PrintedPreferenceStatement { get; init; }

    /// <summary>Gets the places in the document from which the values were read.</summary>
    public IReadOnlyList<ValueSource> Sources { get; init; } = [];
}

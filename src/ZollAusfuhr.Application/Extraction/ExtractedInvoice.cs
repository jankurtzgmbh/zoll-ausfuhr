using ZollAusfuhr.Domain.Invoices;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>One invoice read from a document, with the places its values were read from.</summary>
/// <param name="Invoice">The invoice data.</param>
/// <param name="FirstPage">The number of the page on which the invoice starts.</param>
public sealed record ExtractedInvoice(Invoice Invoice, int FirstPage)
{
    /// <summary>Gets the preference statement as printed on the invoice, or <see langword="null"/> if none was found.</summary>
    public string? PrintedPreferenceStatement { get; init; }

    /// <summary>
    /// Gets a value indicating whether the end of the printed statement could not be told (no closing pattern or end of sentence
    /// before the gap, the line limit or the page end). The text is then only what was read; the correction does not remove or
    /// replace it on its own.
    /// </summary>
    public bool PrintedPreferenceStatementUnclear { get; init; }

    /// <summary>Gets the places in the document from which the values were read.</summary>
    public IReadOnlyList<ValueSource> Sources { get; init; } = [];
}

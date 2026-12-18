using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// The invoices that one declaration covers. Values that are printed once per document (totals, packages, load
/// carriers) hang on the last invoice, so they are checked per declaration and reported at that invoice.
/// </summary>
/// <param name="Indices">The indexes of the invoices in the document.</param>
/// <param name="Invoices">The invoices, in the same order.</param>
internal sealed record Declaration(IReadOnlyList<int> Indices, IReadOnlyList<ExtractedInvoice> Invoices)
{
    /// <summary>Gets the index of the invoice that carries the totals.</summary>
    public int Carrier => Indices[^1];

    public IEnumerable<LineItem> Items => Invoices.SelectMany(extracted => extracted.Invoice.Items);

    public static IReadOnlyList<Declaration> Split(ExtractedDocument document, ShipmentDeclarationMode mode)
    {
        // A document in which no invoice could be read has nothing to declare; its findings come from the extraction.
        if (document.Invoices.Count == 0)
        {
            return [];
        }

        var all = Enumerable.Range(0, document.Invoices.Count).ToList();
        return mode == ShipmentDeclarationMode.OneDeclaration
            ? [new Declaration(all, document.Invoices)]
            : [.. all.Select(index => new Declaration([index], [document.Invoices[index]]))];
    }
}

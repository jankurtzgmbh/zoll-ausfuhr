using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Validation;

/// <summary>
/// Puts freight costs given by hand on the invoice that prints none. The rest of the program then sees them like a printed freight line:
/// they count towards the invoice value that is compared with the printed total and they are part of the declared invoice price.
/// </summary>
internal static class ManualFreight
{
    /// <summary>Returns the document with the freight given by hand, or the document itself if there is nothing to add.</summary>
    /// <param name="document">The invoices as read.</param>
    /// <param name="manual">What the user gave by hand.</param>
    /// <param name="mode">How the tenant declares the invoices of a document.</param>
    /// <returns>The document; the first invoice carries the freight if no invoice prints any.</returns>
    public static ExtractedDocument Apply(ExtractedDocument document, ManualEntries manual, ShipmentDeclarationMode mode)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(manual);

        // The freight belongs to one declaration; for several declarations it is ambiguous and the export refuses it.
        var ambiguous = mode == ShipmentDeclarationMode.OneDeclarationPerInvoice && document.Invoices.Count > 1;
        if (manual.Freight is not { } amount || document.Invoices.Count == 0 || ambiguous || document.Invoices.Any(extracted => extracted.Invoice.Freight is not null))
        {
            return document;
        }

        var first = document.Invoices[0].Invoice;
        var currency = document.Invoices.SelectMany(extracted => extracted.Invoice.Items).Select(item => item.Value?.Currency).OfType<string>().FirstOrDefault() ?? "EUR";
        var money = Money.TryCreate(amount, currency);
        if (!money.IsSuccess)
        {
            return document;
        }

        var invoices = document.Invoices.ToList();
        invoices[0] = invoices[0] with { Invoice = first with { Freight = money.Value } };
        return document with { Invoices = invoices };
    }
}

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

        // The freight belongs to one declaration; for several declarations it is ambiguous and only the freight given for an invoice counts.
        var ambiguous = mode == ShipmentDeclarationMode.OneDeclarationPerInvoice && document.Invoices.Count > 1;
        if (document.Invoices.Count == 0)
        {
            return document;
        }

        var invoices = document.Invoices.ToList();
        var changed = false;
        if (manual.Freight is { } amount && !ambiguous && !invoices.Any(extracted => extracted.Invoice.Freight is not null))
        {
            var money = Money.TryCreate(amount, CurrencyOf(invoices));
            if (money.IsSuccess)
            {
                invoices[0] = invoices[0] with { Invoice = invoices[0].Invoice with { Freight = money.Value } };
                changed = true;
            }
        }

        // The freight given for one invoice goes on that invoice (the first one with the number), if it prints none.
        foreach (var entry in manual.PerInvoice.Where(entry => entry.Freight is not null))
        {
            var index = invoices.FindIndex(extracted => string.Equals(extracted.Invoice.Number.Value, entry.Invoice, StringComparison.Ordinal));
            if (index < 0 || invoices[index].Invoice.Freight is not null)
            {
                continue;
            }

            var money = Money.TryCreate(entry.Freight!.Value, CurrencyOf([invoices[index]]));
            if (money.IsSuccess)
            {
                invoices[index] = invoices[index] with { Invoice = invoices[index].Invoice with { Freight = money.Value } };
                changed = true;
            }
        }

        return changed ? document with { Invoices = invoices } : document;
    }

    private static string CurrencyOf(IEnumerable<ExtractedInvoice> invoices) =>
        invoices.SelectMany(extracted => extracted.Invoice.Items).Select(item => item.Value?.Currency).OfType<string>().FirstOrDefault() ?? "EUR";
}

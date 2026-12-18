using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The gross mass including load carriers; the declaration and the correction of the invoice use the same rule.</summary>
internal static class GrossMassRule
{
    /// <summary>
    /// Returns the gross mass including load carriers: as printed on the invoices; otherwise the gross mass of the goods
    /// (printed total, or the sum of the lines) plus the load carriers at the tenant's weight. The previous
    /// solution declared no mass at all when the user named no load carriers; here the goods' own mass is used.
    /// </summary>
    /// <param name="invoices">The invoices of one declaration.</param>
    /// <param name="tenant">The tenant.</param>
    /// <param name="loadCarriers">The number of load carriers.</param>
    /// <returns>The mass in kilograms; 0 if it cannot be determined.</returns>
    public static decimal For(IReadOnlyList<Invoice> invoices, Tenant tenant, int loadCarriers)
    {
        var printed = invoices.Sum(invoice => invoice.GrossMassIncludingLoadCarriers?.Kilograms ?? 0m);
        if (printed > 0m)
        {
            return printed;
        }

        var goods = invoices.Sum(invoice => invoice.TotalGrossMass?.Kilograms ?? 0m);
        if (goods <= 0m)
        {
            goods = invoices.SelectMany(invoice => invoice.Items).Sum(item => item.GrossMass?.Kilograms ?? 0m);
        }

        return goods <= 0m ? 0m : goods + (Math.Max(loadCarriers, 0) * tenant.Rules.LoadCarrierWeightKg);
    }
}

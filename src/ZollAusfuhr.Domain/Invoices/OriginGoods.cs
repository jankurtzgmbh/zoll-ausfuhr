using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Domain.Invoices;

/// <summary>
/// Tells which items of an invoice are originating goods, that is goods the preference statement can cover (specification 8). The value
/// limit of the statement without authorisation is measured on these goods only (decision 2026-12-19).
/// </summary>
public static class OriginGoods
{
    /// <summary>Determines whether an item is an originating good.</summary>
    /// <param name="item">The item.</param>
    /// <param name="global">The global settings with the EU member states.</param>
    /// <returns>
    /// <see langword="false"/> if the invoice marks the item as non-preferential or the item has an origin outside the EU (a mark
    /// <c>EU</c> does not change that; the check warns about it); otherwise <see langword="true"/>, also without a mark or an origin:
    /// the statement covers all goods "unless otherwise clearly indicated".
    /// </returns>
    public static bool IsOriginating(LineItem item, GlobalSettings global)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(global);
        if (item.PreferenceMark == PreferenceMark.NonPreferential)
        {
            return false;
        }

        return item.Origin is null || global.IsEuMember(item.Origin);
    }
}

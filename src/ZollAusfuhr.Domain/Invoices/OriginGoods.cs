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
    /// <see langword="true"/> only if the invoice marks the item as preferential (<c>EU</c>) and its origin is not outside the EU
    /// (decision 2026-12-19). An item without a mark, marked <c>NU</c> or of non-EU origin does not count (the check warns about an
    /// <c>EU</c> mark on non-EU goods).
    /// </returns>
    public static bool IsOriginating(LineItem item, GlobalSettings global)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(global);
        return item.PreferenceMark == PreferenceMark.Preferential && (item.Origin is null || global.IsEuMember(item.Origin));
    }
}

using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Invoices;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// Turns the invoice lines into customs items: lines without a value add their net mass to the main item with
/// the same position (<c>10-1</c> belongs to <c>10</c>), lines with the same commodity code, origin and federal
/// state become one item, and the items are sorted by commodity code and origin.
/// </summary>
internal static class ItemGrouper
{
    public static IReadOnlyList<ItemGroup> Group(IReadOnlyList<Invoice> invoices, List<ValidationIssue> issues)
    {
        var groups = new Dictionary<(string Hs, string Origin, string State), ItemGroup>();
        var order = new List<ItemGroup>();
        for (var index = 0; index < invoices.Count; index++)
        {
            var items = invoices[index].Items;
            var extraMass = ZeroValueMasses(items, index, issues);
            for (var item = 0; item < items.Count; item++)
            {
                var row = items[item];
                if (!HasValue(row))
                {
                    continue;
                }

                var group = GroupOf(row, index, item, groups, order, issues);
                group?.Add(
                    row.Position,
                    row.Description.Trim(),
                    row.Value!.Amount,
                    (row.NetMass?.Kilograms ?? 0m) + extraMass.GetValueOrDefault(item),
                    row.Quantity?.Amount ?? 0m);
            }
        }

        // The federal state breaks ties between lines of the same code and origin, so that the order does not depend on the order of the lines
        // (the previous solution left such ties to an unstable sort; on its real invoices the lower state came first).
        return [.. order
            .OrderBy(group => group.HsCode.Value, StringComparer.Ordinal)
            .ThenBy(group => group.Origin.Value, StringComparer.Ordinal)
            .ThenBy(group => group.FederalState, StringComparer.Ordinal)];
    }

    public static bool HasValue(LineItem row) => row.Value is { Amount: > 0m };

    private static ItemGroup? GroupOf(
        LineItem row,
        int invoice,
        int item,
        Dictionary<(string Hs, string Origin, string State), ItemGroup> groups,
        List<ItemGroup> order,
        List<ValidationIssue> issues)
    {
        var state = row.Origin is null ? null : row.Origin.Value == "DE" ? row.FederalStateOfOrigin?.Value : DeclarationItem.ForeignFederalState;
        if (row.HsCode is null || row.Origin is null || state is null)
        {
            var field = InvoiceFieldNames.Invoice(invoice, InvoiceFieldNames.Item(item, InvoiceFieldNames.HsCode));
            issues.Add(DeclarationIssues.ItemIncomplete.For(field, row.Position));
            return null;
        }

        var key = (row.HsCode.Value, row.Origin.Value, state);
        if (!groups.TryGetValue(key, out var group))
        {
            group = new ItemGroup(row.HsCode, row.Origin, state);
            groups[key] = group;
            order.Add(group);
        }

        return group;
    }

    /// <summary>Returns, per index of a line with a value, the net mass of the lines without a value that belong to it.</summary>
    private static Dictionary<int, decimal> ZeroValueMasses(IReadOnlyList<LineItem> items, int invoice, List<ValidationIssue> issues)
    {
        var masses = new Dictionary<int, decimal>();
        for (var item = 0; item < items.Count; item++)
        {
            if (HasValue(items[item]))
            {
                continue;
            }

            var main = MainPosition(items[item].Position);
            var target = FindMain(items, main);
            if (target < 0)
            {
                var field = InvoiceFieldNames.Invoice(invoice, InvoiceFieldNames.Item(item, InvoiceFieldNames.Value));
                issues.Add(DeclarationIssues.ZeroValueLineWithoutMainItem.For(field, items[item].Position));
                continue;
            }

            masses[target] = masses.GetValueOrDefault(target) + (items[item].NetMass?.Kilograms ?? 0m);
        }

        return masses;
    }

    private static int FindMain(IReadOnlyList<LineItem> items, string main)
    {
        for (var index = 0; index < items.Count; index++)
        {
            if (HasValue(items[index]) && string.Equals(MainPosition(items[index].Position), main, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static string MainPosition(string position)
    {
        var dash = position.IndexOf('-', StringComparison.Ordinal);
        return dash < 0 ? position : position[..dash];
    }
}

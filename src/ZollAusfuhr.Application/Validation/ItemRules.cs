using System.Globalization;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Items;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Validation;

/// <summary>Checks the item rows of one invoice.</summary>
internal static class ItemRules
{
    public static void Check(Invoice invoice, int index, Tenant tenant, ItemMemory memory, Findings findings)
    {
        if (invoice.Items.Count == 0)
        {
            findings.Add(InvoiceIssues.NoItems, index, InvoiceFieldNames.Items);
        }

        for (var item = 0; item < invoice.Items.Count; item++)
        {
            CheckItem(invoice, item, index, tenant, memory, findings);
        }
    }

    private static void CheckItem(Invoice invoice, int item, int index, Tenant tenant, ItemMemory memory, Findings findings)
    {
        var row = invoice.Items[item];
        var position = row.Position.Length > 0 ? row.Position : (item + 1).ToString(CultureInfo.InvariantCulture);
        string Field(string name) => InvoiceFieldNames.Item(item, name);

        var remembered = memory.Find(row.ItemNumber);
        if (row.HsCode is null)
        {
            if (remembered is null)
            {
                findings.Add(InvoiceIssues.HsCodeMissing, index, Field(InvoiceFieldNames.HsCode), position);
            }
            else
            {
                findings.AddWithSuggestion(remembered.HsCode.Value, InvoiceIssues.HsCodeMissing, index, Field(InvoiceFieldNames.HsCode), position);
            }
        }
        else if (remembered is not null && row.HsCode != remembered.HsCode)
        {
            findings.Add(InvoiceIssues.HsCodeDiffersFromMemory, index, Field(InvoiceFieldNames.HsCode), position, row.HsCode.Value, remembered.HsCode.Value);
        }

        CheckOrigin(row, remembered, position, Field(InvoiceFieldNames.Origin), index, tenant, findings);
        if (row.Quantity is not { Amount: > 0m })
        {
            findings.Add(InvoiceIssues.QuantityMissing, index, Field(InvoiceFieldNames.Quantity), position);
        }

        if (row.NetMass is not { Kilograms: > 0m })
        {
            findings.Add(InvoiceIssues.NetMassMissing, index, Field(InvoiceFieldNames.NetMass), position);
        }

        if (string.IsNullOrWhiteSpace(row.Description))
        {
            findings.Add(InvoiceIssues.DescriptionMissing, index, Field(InvoiceFieldNames.Description), position);
        }

        CheckValue(invoice, item, position, index, findings);
        if (row.NetMass is { } net && row.GrossMass is { } gross && net.Kilograms > gross.Kilograms)
        {
            findings.Add(InvoiceIssues.NetMassAboveGross, index, Field(InvoiceFieldNames.NetMass), position);
        }
    }

    private static void CheckOrigin(
        LineItem row, ItemMemoryEntry? remembered, string position, string field, int index, Tenant tenant, Findings findings)
    {
        if (row.Origin is null)
        {
            if (remembered is null)
            {
                findings.Add(InvoiceIssues.OriginMissing, index, field, position);
            }
            else
            {
                findings.AddWithSuggestion(OriginText(remembered), InvoiceIssues.OriginMissing, index, field, position);
            }
        }
        else if (remembered is not null && OriginDiffers(row, remembered))
        {
            findings.Add(InvoiceIssues.OriginDiffersFromMemory, index, field, position, OriginText(row.Origin, row.FederalStateOfOrigin), OriginText(remembered));
        }
        else if (row.Origin.Value == "DE" && row.FederalStateOfOrigin is null)
        {
            // What the tenant remembered for the item comes first; the tenant's default is only a proposal:
            // the federal state decides on duties and statistics.
            var suggestion = remembered?.Origin.Value == "DE" && remembered.FederalStateOfOrigin is { } state
                ? state.Value
                : tenant.Rules.DefaultFederalStateOfOrigin;
            if (suggestion.Length > 0)
            {
                findings.AddWithSuggestion(suggestion, InvoiceIssues.FederalStateMissing, index, field, position);
            }
            else
            {
                findings.Add(InvoiceIssues.FederalStateMissing, index, field, position);
            }
        }
    }

    private static bool OriginDiffers(LineItem row, ItemMemoryEntry remembered) =>
        row.Origin != remembered.Origin
        || (row.FederalStateOfOrigin is { } printed && remembered.FederalStateOfOrigin is { } stored && printed != stored);

    private static string OriginText(ItemMemoryEntry entry) => OriginText(entry.Origin, entry.FederalStateOfOrigin);

    private static string OriginText(CountryCode country, FederalStateCode? state) =>
        state is null ? country.Value : $"{country.Value}/{state.Value}";

    /// <summary>A line with value 0 is fine if it belongs to a main item (same position before the dash) that has a value.</summary>
    private static void CheckValue(Invoice invoice, int item, string position, int index, Findings findings)
    {
        var row = invoice.Items[item];
        var field = InvoiceFieldNames.Item(item, InvoiceFieldNames.Value);
        if (row.Value is null)
        {
            findings.Add(InvoiceIssues.ValueMissing, index, field, position);
            return;
        }

        if (row.Value.Amount > 0m)
        {
            return;
        }

        // A negative line would lower the checked sum but drop out of the declaration; it does not occur and is refused.
        if (row.Value.Amount < 0m)
        {
            findings.Add(InvoiceIssues.ValueNegative, index, field, position);
            return;
        }

        var main = MainPosition(position);
        var parent = invoice.Items.FirstOrDefault(other =>
            !ReferenceEquals(other, row) && other.Value is { Amount: > 0m } && MainPosition(other.Position) == main);
        if (parent is null)
        {
            findings.Add(InvoiceIssues.ValueMissing, index, field, position);
        }
        else
        {
            findings.Add(InvoiceIssues.ZeroValueLine, index, field, position, parent.Position);
        }
    }

    private static string MainPosition(string position)
    {
        var dash = position.IndexOf('-', StringComparison.Ordinal);
        return dash < 0 ? position : position[..dash];
    }
}

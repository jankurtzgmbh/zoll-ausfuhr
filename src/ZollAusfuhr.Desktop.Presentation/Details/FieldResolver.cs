using System.Globalization;
using System.Text.RegularExpressions;
using ZollAusfuhr.Application.Extraction;

namespace ZollAusfuhr.Desktop.Presentation.Details;

/// <summary>
/// Maps the field of a finding (e.g. <c>invoices[0].importer.country</c>) to the value the data panel shows, so that every finding sits at a
/// value or says plainly that it has none.
/// </summary>
public static partial class FieldResolver
{
    /// <summary>The values of an item in the order of the columns.</summary>
    public static IReadOnlyList<string> ItemColumnNames { get; } =
    [
        InvoiceFieldNames.Position,
        InvoiceFieldNames.ItemNumber,
        InvoiceFieldNames.Description,
        InvoiceFieldNames.Quantity,
        InvoiceFieldNames.Value,
        InvoiceFieldNames.NetMass,
        InvoiceFieldNames.GrossMass,
        InvoiceFieldNames.HsCode,
        InvoiceFieldNames.Origin,
        InvoiceFieldNames.PreferenceMark,
    ];

    /// <summary>The values of the header in the order they are shown.</summary>
    public static IReadOnlyList<string> HeaderNames { get; } =
    [
        InvoiceFieldNames.Number,
        InvoiceFieldNames.DeliveryNoteNumber,
        InvoiceFieldNames.Date,
        InvoiceFieldNames.Incoterm,
        InvoiceFieldNames.Importer,
        InvoiceFieldNames.DeliveryAddress,
        InvoiceFieldNames.Freight,
        InvoiceFieldNames.TotalValue,
        InvoiceFieldNames.TotalGrossMass,
        InvoiceFieldNames.TotalNetMass,
        InvoiceFieldNames.GrossMassIncludingLoadCarriers,
        InvoiceFieldNames.Packages,
        InvoiceFieldNames.PreferenceStatement,
    ];

    /// <summary>Finds where the field of a finding belongs.</summary>
    /// <param name="field">The field of the finding in the document, e.g. <c>invoices[0].items[2].hsCode</c>.</param>
    /// <param name="itemCount">How many items the invoice has; a finding about a position beyond them belongs to the table.</param>
    /// <returns>The invoice (or <see langword="null"/> for a part of the document that is no invoice), the target and the path of the value.</returns>
    public static (int? Invoice, FindingTarget Target, string Path) Resolve(string field, Func<int, int> itemCount)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(itemCount);
        var match = InvoicePath().Match(field);
        if (!match.Success)
        {
            return (null, FindingTarget.Document, string.Empty);
        }

        var invoice = int.Parse(match.Groups["invoice"].Value, CultureInfo.InvariantCulture);
        var inner = match.Groups["rest"].Value;
        var item = ItemPath().Match(inner);
        if (item.Success)
        {
            var index = int.Parse(item.Groups["index"].Value, CultureInfo.InvariantCulture);
            if (index >= itemCount(invoice))
            {
                return (invoice, FindingTarget.ItemTable, string.Empty);
            }

            // A value of an item that has no column is shown at the description of that item.
            var name = ItemColumnNames.Contains(item.Groups["name"].Value, StringComparer.Ordinal) ? item.Groups["name"].Value : InvoiceFieldNames.Description;
            return (invoice, FindingTarget.Field, InvoiceFieldNames.Invoice(invoice, InvoiceFieldNames.Item(index, name)));
        }

        if (inner == InvoiceFieldNames.Items)
        {
            return (invoice, FindingTarget.ItemTable, string.Empty);
        }

        var header = HeaderNameOf(inner);
        return header is null
            ? (invoice, FindingTarget.Document, string.Empty)
            : (invoice, FindingTarget.Field, InvoiceFieldNames.Invoice(invoice, header));
    }

    // Parts of an address belong to the address; the place of the Incoterm belongs to the Incoterm.
    private static string? HeaderNameOf(string inner)
    {
        var name = inner.Split('.')[0];
        if (name == "incotermPlace")
        {
            return InvoiceFieldNames.Incoterm;
        }

        return HeaderNames.Contains(name, StringComparer.Ordinal) ? name : null;
    }

    [GeneratedRegex(@"^invoices\[(?<invoice>\d+)\]\.(?<rest>.+)$", RegexOptions.CultureInvariant)]
    private static partial Regex InvoicePath();

    [GeneratedRegex(@"^items\[(?<index>\d+)\]\.(?<name>\w+)$", RegexOptions.CultureInvariant)]
    private static partial Regex ItemPath();
}

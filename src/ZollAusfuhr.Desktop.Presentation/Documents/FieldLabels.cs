using System.Globalization;
using System.Text.RegularExpressions;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>Names the values of an invoice in German, for the tooltips of the marks in the PDF view and later for the fields.</summary>
public static partial class FieldLabels
{
    /// <summary>Gets the German name of a value of an invoice, e.g. „Rechnungsnummer“ or „Position 3: Warennummer“.</summary>
    /// <param name="field">The path of the value inside the invoice, e.g. <c>number</c> or <c>items[2].hsCode</c>.</param>
    public static string Describe(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var item = ItemPath().Match(field);
        if (item.Success)
        {
            var position = int.Parse(item.Groups["index"].Value, CultureInfo.InvariantCulture) + 1;
            return DesktopText.Format("Field_Item", position, Name(item.Groups["name"].Value));
        }

        return Name(field);
    }

    /// <summary>Gets the path of the number of an invoice in its document, e.g. <c>invoices[1].number</c>; the view goes there for an invoice line.</summary>
    /// <param name="invoice">The position of the invoice in the document.</param>
    public static string InvoiceNumberPath(int invoice) => InvoiceFieldNames.Invoice(invoice, InvoiceFieldNames.Number);

    /// <summary>Gets the invoice a value belongs to, e.g. 1 for <c>invoices[1].items[0].hsCode</c>.</summary>
    /// <param name="field">The path of the value in the document.</param>
    /// <returns>The position of the invoice in the document, or <see langword="null"/> for a path that is not inside an invoice.</returns>
    public static int? InvoiceOfField(string field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var match = InvoicePath().Match(field);
        return match.Success ? int.Parse(match.Groups["index"].Value, CultureInfo.InvariantCulture) : null;
    }

    // A value without a German name keeps its technical name, so that a new field still shows something.
    private static string Name(string name) => DesktopText.Find("Field_" + name) ?? name;

    [GeneratedRegex(@"^invoices\[(?<index>\d+)\]\.", RegexOptions.CultureInvariant)]
    private static partial Regex InvoicePath();

    [GeneratedRegex(@"^items\[(?<index>\d+)\]\.(?<name>\w+)$", RegexOptions.CultureInvariant)]
    private static partial Regex ItemPath();
}

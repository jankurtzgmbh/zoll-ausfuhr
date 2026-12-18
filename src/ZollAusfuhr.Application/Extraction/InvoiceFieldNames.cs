using System.Globalization;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Field paths used in <see cref="ValueSource.Field"/> and in the issues of an extraction.</summary>
public static class InvoiceFieldNames
{
    /// <summary>The invoice number.</summary>
    public const string Number = "number";

    /// <summary>The delivery note number.</summary>
    public const string DeliveryNoteNumber = "deliveryNoteNumber";

    /// <summary>The invoice date.</summary>
    public const string Date = "date";

    /// <summary>The Incoterm.</summary>
    public const string Incoterm = "incoterm";

    /// <summary>The printed total value.</summary>
    public const string TotalValue = "totalValue";

    /// <summary>The printed total gross mass.</summary>
    public const string TotalGrossMass = "totalGrossMass";

    /// <summary>The printed total net mass.</summary>
    public const string TotalNetMass = "totalNetMass";

    /// <summary>The printed gross mass including load carriers.</summary>
    public const string GrossMassIncludingLoadCarriers = "grossMassIncludingLoadCarriers";

    /// <summary>The printed number of packages.</summary>
    public const string Packages = "packages";

    /// <summary>The importer address; one source per printed line.</summary>
    public const string Importer = "importer";

    /// <summary>The delivery address; one source per printed line.</summary>
    public const string DeliveryAddress = "deliveryAddress";

    /// <summary>The freight rows; one source per row.</summary>
    public const string Freight = "freight";

    /// <summary>The printed preference statement; one source per printed line.</summary>
    public const string PreferenceStatement = "preferenceStatement";

    /// <summary>The item table as a whole.</summary>
    public const string Items = "items";

    /// <summary>The position number of an item.</summary>
    public const string Position = "position";

    /// <summary>The item number of an item.</summary>
    public const string ItemNumber = "itemNumber";

    /// <summary>The description of an item; one source per printed line.</summary>
    public const string Description = "description";

    /// <summary>The quantity of an item.</summary>
    public const string Quantity = "quantity";

    /// <summary>The line value of an item.</summary>
    public const string Value = "value";

    /// <summary>The net mass of an item.</summary>
    public const string NetMass = "netMass";

    /// <summary>The gross mass of an item.</summary>
    public const string GrossMass = "grossMass";

    /// <summary>The commodity code of an item.</summary>
    public const string HsCode = "hsCode";

    /// <summary>The origin of an item (country and federal state).</summary>
    public const string Origin = "origin";

    /// <summary>The preference mark of an item.</summary>
    public const string PreferenceMark = "preferenceMark";

    /// <summary>Builds the path of a value of an item, e.g. <c>items[2].hsCode</c>.</summary>
    /// <param name="index">The index of the item in <see cref="Domain.Invoices.Invoice.Items"/>.</param>
    /// <param name="name">The name of the value.</param>
    /// <returns>The field path.</returns>
    public static string Item(int index, string name) =>
        string.Create(CultureInfo.InvariantCulture, $"{Items}[{index}].{name}");

    /// <summary>Builds the path of a value of an invoice inside a document, e.g. <c>invoices[1].date</c>.</summary>
    /// <param name="index">The index of the invoice in <see cref="ExtractedDocument.Invoices"/>.</param>
    /// <param name="field">The field path inside the invoice.</param>
    /// <returns>The field path.</returns>
    public static string Invoice(int index, string field) =>
        string.Create(CultureInfo.InvariantCulture, $"invoices[{index}].{field}");

    /// <summary>
    /// Builds the path of a value of a section that was skipped because no invoice could be read from it, e.g.
    /// <c>skippedInvoices[1].number</c>. It never matches an invoice of <see cref="ExtractedDocument.Invoices"/>.
    /// </summary>
    /// <param name="section">The index of the section among all sections that start with an invoice.</param>
    /// <param name="field">The field path inside the invoice.</param>
    /// <returns>The field path.</returns>
    public static string SkippedInvoice(int section, string field) =>
        string.Create(CultureInfo.InvariantCulture, $"skippedInvoices[{section}].{field}");
}

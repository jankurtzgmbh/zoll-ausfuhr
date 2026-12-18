using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Invoices;

/// <summary>A commercial invoice as read from a document. Missing values are <see langword="null"/>.</summary>
public sealed record Invoice
{
    /// <summary>Initializes a new instance of the <see cref="Invoice"/> class.</summary>
    /// <param name="number">The invoice number.</param>
    public Invoice(InvoiceNumber number)
    {
        ArgumentNullException.ThrowIfNull(number);
        Number = number;
    }

    /// <summary>Gets the invoice number.</summary>
    public InvoiceNumber Number { get; }

    /// <summary>Gets the delivery note number.</summary>
    public string? DeliveryNoteNumber { get; init; }

    /// <summary>Gets the invoice date.</summary>
    public DateOnly? Date { get; init; }

    /// <summary>Gets the Incoterm.</summary>
    public Incoterm? Incoterm { get; init; }

    /// <summary>Gets the place named with the Incoterm.</summary>
    public string? IncotermPlace { get; init; }

    /// <summary>Gets the importer (invoice address).</summary>
    public Address? Importer { get; init; }

    /// <summary>Gets the delivery address.</summary>
    public Address? DeliveryAddress { get; init; }

    /// <summary>Gets the item rows (without freight items).</summary>
    public IReadOnlyList<LineItem> Items { get; init; } = [];

    /// <summary>Gets the sum of the freight items.</summary>
    public Money? Freight { get; init; }

    /// <summary>Gets the total value printed on the invoice.</summary>
    public Money? TotalValue { get; init; }

    /// <summary>Gets the total gross mass printed on the invoice.</summary>
    public Mass? TotalGrossMass { get; init; }

    /// <summary>Gets the total net mass printed on the invoice.</summary>
    public Mass? TotalNetMass { get; init; }

    /// <summary>Gets the gross mass including load carriers, if printed.</summary>
    public Mass? GrossMassIncludingLoadCarriers { get; init; }

    /// <summary>Gets the number of packages, if printed.</summary>
    public int? Packages { get; init; }

    /// <summary>
    /// Gets the preference statement chosen by the user for this invoice, replacing the destination country's
    /// default (see <see cref="Tenants.PreferenceStatementDefaults"/>); <see langword="null"/> keeps the default.
    /// </summary>
    public string? PreferenceStatementOverride { get; init; }
}

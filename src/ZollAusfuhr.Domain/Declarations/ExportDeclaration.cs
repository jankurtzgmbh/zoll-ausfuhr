using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>
/// An export declaration in the neutral form of the application, ready to be written for a customs software
/// (first target: Z-ATLAS <c>E_EXP_DAT</c> V30). It holds meaning, not file format: element names and constants
/// belong to the writer.
/// </summary>
public sealed record ExportDeclaration
{
    /// <summary>Gets the company that files the declaration.</summary>
    public required Declarant Declarant { get; init; }

    /// <summary>Gets the reference of the declaration: the number of the first invoice.</summary>
    public required string Reference { get; init; }

    /// <summary>Gets the numbers of all invoices; each is entered as document N380 at item 1.</summary>
    public required IReadOnlyList<string> InvoiceNumbers { get; init; }

    /// <summary>Gets the delivery note numbers, separated by commas (unique consignment reference); empty if there is none.</summary>
    public string DeliveryNoteReference { get; init; } = string.Empty;

    /// <summary>Gets the consignee.</summary>
    public required Address Consignee { get; init; }

    /// <summary>Gets the destination country.</summary>
    public required CountryCode Destination { get; init; }

    /// <summary>Gets the Incoterm.</summary>
    public required Incoterm Incoterm { get; init; }

    /// <summary>Gets the place named with the Incoterm.</summary>
    public required string IncotermPlace { get; init; }

    /// <summary>Gets the goods location where the goods are presented.</summary>
    public required GoodsLocation GoodsLocation { get; init; }

    /// <summary>Gets the export customs office, taken from the goods location.</summary>
    public required CustomsOfficeNumber ExportCustomsOffice { get; init; }

    /// <summary>Gets the exit customs office.</summary>
    public required CustomsOfficeNumber ExitCustomsOffice { get; init; }

    /// <summary>Gets the inland mode of transport; at the border road is always declared.</summary>
    public required string TransportMode { get; init; }

    /// <summary>Gets the route from the country of export to the destination.</summary>
    public required IReadOnlyList<RouteStop> Route { get; init; }

    /// <summary>Gets the value of the declaration: the items plus freight.</summary>
    public required Money InvoiceValue { get; init; }

    /// <summary>Gets the gross mass including load carriers.</summary>
    public required Mass GrossMass { get; init; }

    /// <summary>Gets the number of packages.</summary>
    public required int Packages { get; init; }

    /// <summary>Gets a value indicating whether the goods were repacked (changes the package text of the invoice).</summary>
    public bool Repacked { get; init; }

    /// <summary>Gets the number of load carriers (pallets).</summary>
    public int LoadCarriers { get; init; }

    /// <summary>Gets the start of the time window in which the goods are presented.</summary>
    public required DateTime PresentationFrom { get; init; }

    /// <summary>Gets the end of the time window in which the goods are presented.</summary>
    public required DateTime PresentationTo { get; init; }

    /// <summary>Gets the customs items, sorted by commodity code and origin.</summary>
    public required IReadOnlyList<DeclarationItem> Items { get; init; }
}

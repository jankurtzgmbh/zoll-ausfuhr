namespace ZollAusfuhr.Domain.Layouts;

/// <summary>A single value that a layout profile reads from an invoice outside the item table.</summary>
public enum HeaderField
{
    /// <summary>The invoice number.</summary>
    InvoiceNumber = 0,

    /// <summary>The delivery note number.</summary>
    DeliveryNoteNumber = 1,

    /// <summary>The invoice date.</summary>
    InvoiceDate = 2,

    /// <summary>The three-letter Incoterm.</summary>
    Incoterm = 3,

    /// <summary>The total value of the shipment.</summary>
    TotalValue = 4,

    /// <summary>The total gross mass of the shipment.</summary>
    TotalGrossMass = 5,

    /// <summary>The total net mass of the shipment.</summary>
    TotalNetMass = 6,

    /// <summary>The gross mass including load carriers.</summary>
    GrossMassInclLoadCarriers = 7,

    /// <summary>The number of packages.</summary>
    Packages = 8,
}

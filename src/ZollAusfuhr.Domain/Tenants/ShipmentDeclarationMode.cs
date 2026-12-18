namespace ZollAusfuhr.Domain.Tenants;

/// <summary>How a PDF with several invoices (consolidated shipment) is declared (open question Q3).</summary>
public enum ShipmentDeclarationMode
{
    /// <summary>One declaration lists all invoices of the shipment.</summary>
    OneDeclaration = 0,

    /// <summary>One declaration per invoice.</summary>
    OneDeclarationPerInvoice = 1,
}

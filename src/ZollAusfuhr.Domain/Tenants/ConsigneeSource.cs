namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Which address block of the invoice is used as consignee by default.</summary>
public enum ConsigneeSource
{
    /// <summary>The delivery address.</summary>
    DeliveryAddress = 0,

    /// <summary>The importer (invoice address).</summary>
    Importer = 1,
}

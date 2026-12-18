namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>One row of the item table of a synthetic invoice.</summary>
public sealed record SampleLine
{
    /// <summary>Text in the position column.</summary>
    public required string Position { get; init; }

    public string ItemNumber { get; init; } = string.Empty;

    public required string Description { get; init; }

    public string DescriptionContinued { get; init; } = string.Empty;

    public required decimal UnitPrice { get; init; }

    public required decimal Quantity { get; init; }

    public string HsCode { get; init; } = string.Empty;

    public decimal NetPerUnit { get; init; }

    public decimal GrossPerUnit { get; init; }

    public string Origin { get; init; } = string.Empty;

    public string PreferenceMark { get; init; } = string.Empty;

    /// <summary>Freight rows carry the freight keyword as item number and have no weights, HS code, origin or preference mark.</summary>
    public bool IsFreight { get; init; }

    public decimal Total => UnitPrice * Quantity;

    public decimal NetTotal => NetPerUnit * Quantity;

    public decimal GrossTotal => GrossPerUnit * Quantity;
}

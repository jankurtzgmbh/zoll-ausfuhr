namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>One invoice inside a synthetic document. A document can hold several (consolidated shipment).</summary>
public sealed record SampleInvoice
{
    public required string Number { get; init; }

    public required string DeliveryNote { get; init; }

    public required DateOnly Date { get; init; }

    public required IReadOnlyList<string> Importer { get; init; }

    public IReadOnlyList<string> DeliveryAddress { get; init; } = [];

    public required IReadOnlyList<SampleLine> Lines { get; init; }
}

namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record StorageDto
{
    public string? Declarations { get; init; }

    public string? Invoices { get; init; }

    public string? InvoiceFileName { get; init; }

    public string? XmlArchive { get; init; }

    public List<string>? FormerServers { get; init; }
}

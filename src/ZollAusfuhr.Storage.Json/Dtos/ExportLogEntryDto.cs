namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>One line of tenants/&lt;ID&gt;/data/export-log.jsonl.</summary>
internal sealed record ExportLogEntryDto
{
    public string? Timestamp { get; init; }

    public string? User { get; init; }

    public string? Machine { get; init; }

    public string? ApplicationVersion { get; init; }

    public List<string>? InvoiceNumbers { get; init; }

    public string? DeliveryNoteReference { get; init; }

    public string? Destination { get; init; }

    public decimal? Value { get; init; }

    public string? Currency { get; init; }

    public decimal? GrossMassKilograms { get; init; }

    public string? PreferenceMode { get; init; }

    public string? FileName { get; init; }

    public string? InvoiceFileName { get; init; }

    public List<string>? EmbeddedFonts { get; init; }

    public List<string>? AcceptedWarnings { get; init; }
}

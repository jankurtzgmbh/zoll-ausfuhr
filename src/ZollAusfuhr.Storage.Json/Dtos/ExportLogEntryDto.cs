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

    public string? ArchiveFileName { get; init; }

    public string? DeclarationFolder { get; init; }

    public string? InvoiceFolder { get; init; }

    public string? ArchiveFolder { get; init; }

    public string? RateDay { get; init; }

    public List<ExportLogRateDto>? Rates { get; init; }

    public List<string>? AcceptedWarnings { get; init; }

    public List<ExportLogWarningDto>? AcceptedWarningDetails { get; init; }

    public string? Status { get; init; }

    public string? OperationId { get; init; }
}

/// <summary>An accepted warning in a line of the export log.</summary>
internal sealed record ExportLogWarningDto
{
    public string? Code { get; init; }

    public List<string>? InvoiceNumbers { get; init; }

    public string? Text { get; init; }
}

/// <summary>A customs exchange rate in a line of the export log.</summary>
internal sealed record ExportLogRateDto
{
    public string? Currency { get; init; }

    public decimal? UnitsPerEuro { get; init; }

    public string? ValidFrom { get; init; }

    public string? ValidTo { get; init; }
}

namespace ZollAusfuhr.Storage.Json.Dtos;

/// <summary>Times as "HH:mm", dates as "yyyy-MM-dd"; parsed by the mapper with clear errors.</summary>
internal sealed record PresentationDto
{
    public string? CutoffTime { get; init; }

    public int? WorkingDaysBeforeCutoff { get; init; }

    public int? WorkingDaysAfterCutoff { get; init; }

    public TimeWindowDto? TimeWindow { get; init; }

    public List<string>? ClosureDays { get; init; }

    public int? MaxWorkingDaysAhead { get; init; }
}

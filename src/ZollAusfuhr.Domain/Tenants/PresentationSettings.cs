namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Tenant rules for proposing the presentation date (Gestellungsdatum) and its time window.</summary>
public sealed record PresentationSettings
{
    /// <summary>Gets the latest time of day (inclusive, minute precision) for the shorter lead time.</summary>
    public TimeOnly CutoffTime { get; init; } = new(11, 30);

    /// <summary>Gets the number of working days added up to and including the cut-off time.</summary>
    public int WorkingDaysBeforeCutoff { get; init; } = 1;

    /// <summary>Gets the number of working days added after the cut-off time.</summary>
    public int WorkingDaysAfterCutoff { get; init; } = 2;

    /// <summary>Gets the start of the presentation time window.</summary>
    public TimeOnly TimeWindowFrom { get; init; } = new(8, 0);

    /// <summary>Gets the end of the presentation time window.</summary>
    public TimeOnly TimeWindowTo { get; init; } = new(10, 0);

    /// <summary>Gets the tenant's closure days (e.g. 24 and 31 December, company holidays).</summary>
    public IReadOnlyList<DateOnly> ClosureDays { get; init; } = [];

    /// <summary>Gets the number of working days ahead above which a chosen date produces a warning.</summary>
    public int MaxWorkingDaysAhead { get; init; } = 10;
}

using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Storage.Json.Dtos;

namespace ZollAusfuhr.Storage.Json.Mapping;

internal static class PresentationMapper
{
    public static PresentationSettings ToDomain(PresentationDto dto)
    {
        var defaults = new PresentationSettings();
        return new PresentationSettings
        {
            CutoffTime = TextValues.Time(dto.CutoffTime, defaults.CutoffTime, "presentation.cutoffTime"),
            WorkingDaysBeforeCutoff = dto.WorkingDaysBeforeCutoff ?? defaults.WorkingDaysBeforeCutoff,
            WorkingDaysAfterCutoff = dto.WorkingDaysAfterCutoff ?? defaults.WorkingDaysAfterCutoff,
            TimeWindowFrom = TextValues.Time(dto.TimeWindow?.From, defaults.TimeWindowFrom, "presentation.timeWindow.from"),
            TimeWindowTo = TextValues.Time(dto.TimeWindow?.To, defaults.TimeWindowTo, "presentation.timeWindow.to"),
            ClosureDays = [.. (dto.ClosureDays ?? []).Select((d, i) => TextValues.Date(d, $"presentation.closureDays[{i}]"))],
            MaxWorkingDaysAhead = dto.MaxWorkingDaysAhead ?? defaults.MaxWorkingDaysAhead,
        };
    }

    public static PresentationDto ToDto(PresentationSettings settings) => new()
    {
        CutoffTime = TextValues.Format(settings.CutoffTime),
        WorkingDaysBeforeCutoff = settings.WorkingDaysBeforeCutoff,
        WorkingDaysAfterCutoff = settings.WorkingDaysAfterCutoff,
        TimeWindow = new TimeWindowDto { From = TextValues.Format(settings.TimeWindowFrom), To = TextValues.Format(settings.TimeWindowTo) },
        ClosureDays = [.. settings.ClosureDays.Select(TextValues.Format)],
        MaxWorkingDaysAhead = settings.MaxWorkingDaysAhead,
    };
}

using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Domain.Calendar;

/// <summary>Proposes the presentation date (specification 6.1).</summary>
public static class PresentationDateCalculator
{
    /// <summary>
    /// Proposes the presentation date for a declaration prepared at <paramref name="preparedAt"/>.
    /// Up to and including the cut-off time the date lies the configured "before" number of working days ahead,
    /// otherwise the "after" number. The time is compared with minute precision: 11:30:59 counts as 11:30.
    /// </summary>
    /// <param name="preparedAt">Local time at the goods location when the declaration is prepared.</param>
    /// <param name="settings">The tenant's presentation settings.</param>
    /// <param name="calendar">The working-day calendar of the goods location.</param>
    /// <returns>The proposed date; always a working day.</returns>
    public static DateOnly Propose(DateTime preparedAt, PresentationSettings settings, WorkingDayCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(calendar);

        var timeOfDay = new TimeOnly(preparedAt.Hour, preparedAt.Minute);
        var workingDays = timeOfDay <= settings.CutoffTime
            ? settings.WorkingDaysBeforeCutoff
            : settings.WorkingDaysAfterCutoff;

        return calendar.AddWorkingDays(DateOnly.FromDateTime(preparedAt), workingDays);
    }
}

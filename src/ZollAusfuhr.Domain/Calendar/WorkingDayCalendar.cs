using System.Collections.Concurrent;

namespace ZollAusfuhr.Domain.Calendar;

/// <summary>
/// Working days of a goods location: Monday to Friday without the public holidays of its region
/// and without the tenant's closure days.
/// </summary>
public sealed class WorkingDayCalendar
{
    private readonly HolidayRegion _region;
    private readonly HashSet<DateOnly> _closureDays;
    private readonly ConcurrentDictionary<int, IReadOnlySet<DateOnly>> _holidays = new();

    /// <summary>Initializes a new instance of the <see cref="WorkingDayCalendar"/> class.</summary>
    /// <param name="region">The region whose public holidays apply.</param>
    /// <param name="closureDays">Additional non-working days of the tenant.</param>
    public WorkingDayCalendar(HolidayRegion region, IEnumerable<DateOnly> closureDays)
    {
        ArgumentNullException.ThrowIfNull(region);
        ArgumentNullException.ThrowIfNull(closureDays);
        _region = region;
        _closureDays = [.. closureDays];
    }

    /// <summary>Determines whether a day is a working day.</summary>
    /// <param name="day">The day.</param>
    /// <returns><see langword="true"/> for a working day.</returns>
    public bool IsWorkingDay(DateOnly day) =>
        day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
        && !_closureDays.Contains(day)
        && !_holidays.GetOrAdd(day.Year, year => GermanPublicHolidays.For(year, _region)).Contains(day);

    /// <summary>Returns the working day that lies <paramref name="count"/> working days after <paramref name="start"/>.</summary>
    /// <param name="start">The day to count from; it is not counted itself.</param>
    /// <param name="count">The number of working days, at least 1.</param>
    /// <returns>The resulting working day.</returns>
    public DateOnly AddWorkingDays(DateOnly start, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var day = start;
        for (var found = 0; found < count;)
        {
            day = day.AddDays(1);
            if (IsWorkingDay(day))
            {
                found++;
            }
        }

        return day;
    }

    /// <summary>Counts the working days after <paramref name="from"/> up to and including <paramref name="to"/>.</summary>
    /// <param name="from">The start day (not counted).</param>
    /// <param name="to">The end day (counted if it is a working day).</param>
    /// <param name="limit">Stop counting once this number is reached.</param>
    /// <returns>
    /// The number of working days, at most <paramref name="limit"/>; 0 if <paramref name="to"/> is not after <paramref name="from"/>.
    /// </returns>
    public int CountWorkingDays(DateOnly from, DateOnly to, int limit = int.MaxValue)
    {
        var count = 0;
        for (var day = from.AddDays(1); day <= to && count < limit; day = day.AddDays(1))
        {
            if (IsWorkingDay(day))
            {
                count++;
            }
        }

        return count;
    }
}

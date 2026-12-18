using System.Globalization;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Domain.Calendar;

/// <summary>Checks a presentation date chosen or confirmed by the user (specification 6.1).</summary>
public static class PresentationDateValidator
{
    /// <summary>The field path used in the issues.</summary>
    public const string Field = "presentationDate";

    /// <summary>Validates a presentation date.</summary>
    /// <param name="date">The chosen date.</param>
    /// <param name="today">Today's date at the goods location.</param>
    /// <param name="settings">The tenant's presentation settings.</param>
    /// <param name="calendar">The working-day calendar of the goods location.</param>
    /// <returns>The issues; empty if the date is plausible.</returns>
    public static IReadOnlyList<ValidationIssue> Validate(
        DateOnly date, DateOnly today, PresentationSettings settings, WorkingDayCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(calendar);

        if (date < today)
        {
            return [PresentationIssues.DateInPast.For(Field, Format(date))];
        }

        var farAhead = PresentationIssues.DateFarAhead.For(
            Field, Format(date), settings.MaxWorkingDaysAhead.ToString(CultureInfo.InvariantCulture));

        // Dates beyond the holiday calendar are always far ahead; checking them would fail.
        if (date.Year > GermanPublicHolidays.MaxYear)
        {
            return [farAhead];
        }

        var issues = new List<ValidationIssue>();
        if (!calendar.IsWorkingDay(date))
        {
            issues.Add(PresentationIssues.DateNotWorkingDay.For(Field, Format(date)));
        }

        // Counting stops after the limit, so a typo like 2062 instead of 2026 stays cheap.
        var limit = settings.MaxWorkingDaysAhead < int.MaxValue ? settings.MaxWorkingDaysAhead + 1 : int.MaxValue;
        var ahead = calendar.CountWorkingDays(today, date, limit);
        if (ahead > settings.MaxWorkingDaysAhead)
        {
            issues.Add(farAhead);
        }

        return issues;
    }

    private static string Format(DateOnly date) => date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
}

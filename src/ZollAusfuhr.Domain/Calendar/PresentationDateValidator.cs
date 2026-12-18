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
            return [PresentationIssues.DateInPast.For(Field, date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture))];
        }

        var issues = new List<ValidationIssue>();
        if (!calendar.IsWorkingDay(date))
        {
            issues.Add(PresentationIssues.DateNotWorkingDay.For(Field, date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)));
        }

        var ahead = calendar.CountWorkingDays(today, date);
        if (ahead > settings.MaxWorkingDaysAhead)
        {
            issues.Add(PresentationIssues.DateFarAhead.For(
                Field, ahead.ToString(CultureInfo.InvariantCulture), settings.MaxWorkingDaysAhead.ToString(CultureInfo.InvariantCulture)));
        }

        return issues;
    }
}

using ZollAusfuhr.Domain.Calendar;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Application.Presentation;

/// <summary>Proposes and checks presentation dates using the current time at the goods location.</summary>
/// <param name="timeProvider">The clock.</param>
public sealed class PresentationDateService(TimeProvider timeProvider)
{
    /// <summary>The time zone of all German goods locations.</summary>
    public const string TimeZoneId = "Europe/Berlin";

    // Resolved on first use so that a missing time zone fails one call, not the type initializer.
    private static readonly Lazy<TimeZoneInfo> GermanTimeZone = new(() => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId));

    /// <summary>Proposes the presentation date for a declaration prepared now.</summary>
    /// <param name="tenant">The tenant (presentation settings and closure days).</param>
    /// <param name="location">The goods location (holiday region).</param>
    /// <returns>The proposed date, or an error if the holiday region is invalid.</returns>
    public Result<DateOnly> Propose(Tenant tenant, GoodsLocation location)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var calendar = CalendarFor(tenant, location);
        return calendar.IsSuccess
            ? PresentationDateCalculator.Propose(LocalNow(), tenant.Presentation, calendar.Value)
            : calendar.Error!;
    }

    /// <summary>Checks a presentation date chosen by the user.</summary>
    /// <param name="date">The chosen date.</param>
    /// <param name="tenant">The tenant.</param>
    /// <param name="location">The goods location.</param>
    /// <returns>The issues, or an error if the holiday region is invalid.</returns>
    public Result<IReadOnlyList<ValidationIssue>> Validate(DateOnly date, Tenant tenant, GoodsLocation location)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var calendar = CalendarFor(tenant, location);
        if (!calendar.IsSuccess)
        {
            return calendar.Error!;
        }

        var today = DateOnly.FromDateTime(LocalNow());
        return Result.Ok(PresentationDateValidator.Validate(date, today, tenant.Presentation, calendar.Value));
    }

    private static Result<WorkingDayCalendar> CalendarFor(Tenant tenant, GoodsLocation location)
    {
        ArgumentNullException.ThrowIfNull(location);
        var region = HolidayRegion.TryCreate(location.HolidayRegion);
        return region.IsSuccess
            ? new WorkingDayCalendar(region.Value, tenant.Presentation.ClosureDays)
            : region.Error!;
    }

    private DateTime LocalNow() => TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), GermanTimeZone.Value).DateTime;
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Calendar;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Domain.Tests.Calendar;

public sealed class PresentationDateCalculatorTests
{
    private static readonly PresentationSettings Defaults = new();

    /// <summary>The reference examples of specification 6.1 (cut-off 11:30, DE-BW, no closure days).</summary>
    [Theory]
    [InlineData("2027-01-04 11:00", "2027-01-05")]
    [InlineData("2027-01-04 12:00", "2027-01-07")]
    [InlineData("2027-01-08 11:30", "2027-01-11")]
    [InlineData("2027-01-08 11:31", "2027-01-12")]
    [InlineData("2027-01-09 09:00", "2027-01-11")]
    [InlineData("2027-03-25 10:00", "2027-03-30")]
    [InlineData("2027-03-25 12:00", "2027-03-31")]
    public void ProposeSpecificationExamples(string preparedAt, string expected)
    {
        var proposal = PresentationDateCalculator.Propose(At(preparedAt), Defaults, Calendar());

        proposal.ShouldBe(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ProposeComparesCutoffWithMinutePrecision()
    {
        var preparedAt = new DateTime(2027, 1, 8, 11, 30, 59, DateTimeKind.Unspecified);

        PresentationDateCalculator.Propose(preparedAt, Defaults, Calendar()).ShouldBe(new DateOnly(2027, 1, 11));
    }

    [Fact]
    public void ProposeSkipsClosureDays()
    {
        var calendar = new WorkingDayCalendar(Region(), [new DateOnly(2027, 1, 5)]);

        PresentationDateCalculator.Propose(At("2027-01-04 11:00"), Defaults, calendar)
            .ShouldBe(new DateOnly(2027, 1, 7));
    }

    [Fact]
    public void ProposeUsesConfiguredCutoffAndWorkingDays()
    {
        var settings = new PresentationSettings
        {
            CutoffTime = new TimeOnly(14, 0),
            WorkingDaysBeforeCutoff = 2,
            WorkingDaysAfterCutoff = 3,
        };

        PresentationDateCalculator.Propose(At("2027-01-11 13:00"), settings, Calendar()).ShouldBe(new DateOnly(2027, 1, 13));
        PresentationDateCalculator.Propose(At("2027-01-11 14:01"), settings, Calendar()).ShouldBe(new DateOnly(2027, 1, 14));
    }

    [Fact]
    public void CalendarCountsWorkingDaysAndRejectsZeroCount()
    {
        var calendar = Calendar();

        calendar.CountWorkingDays(new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 11)).ShouldBe(4);
        calendar.CountWorkingDays(new DateOnly(2027, 1, 11), new DateOnly(2027, 1, 4)).ShouldBe(0);
        Should.Throw<ArgumentOutOfRangeException>(() => calendar.AddWorkingDays(new DateOnly(2027, 1, 4), 0));
    }

    internal static WorkingDayCalendar Calendar() => new(Region(), []);

    private static HolidayRegion Region() => HolidayRegion.TryCreate("DE-BW").Value;

    private static DateTime At(string value) =>
        DateTime.ParseExact(value, "yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
}

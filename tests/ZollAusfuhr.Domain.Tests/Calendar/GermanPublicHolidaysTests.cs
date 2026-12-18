using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Calendar;

namespace ZollAusfuhr.Domain.Tests.Calendar;

public sealed class GermanPublicHolidaysTests
{
    [Theory]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2038, 4, 25)]
    public void EasterSundayMatchesKnownDates(int year, int month, int day)
    {
        GermanPublicHolidays.EasterSunday(year).ShouldBe(new DateOnly(year, month, day));
    }

    [Fact]
    public void BadenWuerttemberg2027HasTwelveHolidays()
    {
        var holidays = GermanPublicHolidays.For(2027, Region("DE-BW"));

        holidays.Order().ShouldBe(
        [
            new DateOnly(2027, 1, 1), new DateOnly(2027, 1, 6), new DateOnly(2027, 3, 26),
            new DateOnly(2027, 3, 29), new DateOnly(2027, 5, 1), new DateOnly(2027, 5, 6),
            new DateOnly(2027, 5, 17), new DateOnly(2027, 5, 27), new DateOnly(2027, 10, 3),
            new DateOnly(2027, 11, 1), new DateOnly(2027, 12, 25), new DateOnly(2027, 12, 26),
        ]);
    }

    [Theory]
    [InlineData("DE-SN", 2027, 11, 17, true)]
    [InlineData("DE-BW", 2027, 11, 17, false)]
    [InlineData("DE-SN", 2026, 11, 18, true)]
    [InlineData("DE-BE", 2027, 3, 8, true)]
    [InlineData("DE-BE", 2018, 3, 8, false)]
    [InlineData("DE-MV", 2023, 3, 8, true)]
    [InlineData("DE-MV", 2022, 3, 8, false)]
    [InlineData("DE-TH", 2027, 9, 20, true)]
    [InlineData("DE-SL", 2027, 8, 15, true)]
    [InlineData("DE-BY", 2027, 8, 15, false)]
    [InlineData("DE-NI", 2027, 10, 31, true)]
    [InlineData("DE-NI", 2016, 10, 31, false)]
    [InlineData("DE-BW", 2017, 10, 31, true)]
    [InlineData("DE-BW", 2027, 10, 31, false)]
    [InlineData("DE-HE", 2027, 5, 27, true)]
    [InlineData("DE-HH", 2027, 5, 27, false)]
    [InlineData("DE-ST", 2027, 1, 6, true)]
    [InlineData("DE-NW", 2027, 1, 6, false)]
    public void StateSpecificHolidays(string region, int year, int month, int day, bool isHoliday)
    {
        GermanPublicHolidays.For(year, Region(region)).Contains(new DateOnly(year, month, day)).ShouldBe(isHoliday);
    }

    [Theory]
    [InlineData(1989)]
    [InlineData(2201)]
    public void YearOutsideSupportedRangeThrows(int year)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => GermanPublicHolidays.For(year, Region("DE-BW")));
    }

    [Theory]
    [InlineData("de-bw", true)]
    [InlineData("DE-XX", false)]
    [InlineData("AT-9", false)]
    [InlineData(null, false)]
    public void HolidayRegionAcceptsGermanStatesOnly(string? input, bool valid)
    {
        HolidayRegion.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Fact]
    public void HolidayRegionExposesStateAndCode()
    {
        var region = Region("de-bw");

        region.Code.ShouldBe("DE-BW");
        region.State.ShouldBe("BW");
        region.ToString().ShouldBe("DE-BW");
    }

    private static HolidayRegion Region(string code) => HolidayRegion.TryCreate(code).Value;
}

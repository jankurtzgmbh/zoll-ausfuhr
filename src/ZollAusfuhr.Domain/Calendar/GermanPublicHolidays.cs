namespace ZollAusfuhr.Domain.Calendar;

/// <summary>
/// Calculates statutory public holidays of a German federal state (fixed dates and Easter-based dates).
/// Holidays that apply only in parts of a state (e.g. Assumption Day in Catholic communities of Bavaria,
/// Corpus Christi in parts of Saxony and Thuringia, Augsburg Peace Festival) are not included; a tenant
/// that needs them lists them as closure days.
/// </summary>
public static class GermanPublicHolidays
{
    /// <summary>The first supported year.</summary>
    public const int MinYear = 1990;

    /// <summary>The last supported year.</summary>
    public const int MaxYear = 2200;

    private static readonly string[] EpiphanyStates = ["BW", "BY", "ST"];
    private static readonly string[] CorpusChristiStates = ["BW", "BY", "HE", "NW", "RP", "SL"];
    private static readonly string[] AllSaintsStates = ["BW", "BY", "NW", "RP", "SL"];
    private static readonly string[] ReformationStatesSince1990 = ["BB", "MV", "SN", "ST", "TH"];
    private static readonly string[] ReformationStatesSince2018 = ["HB", "HH", "NI", "SH"];

    /// <summary>Returns the public holidays of a year in a region.</summary>
    /// <param name="year">The year (1990 to 2200).</param>
    /// <param name="region">The federal state.</param>
    /// <returns>The holiday dates.</returns>
    public static IReadOnlySet<DateOnly> For(int year, HolidayRegion region)
    {
        ArgumentNullException.ThrowIfNull(region);
        ArgumentOutOfRangeException.ThrowIfLessThan(year, MinYear);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(year, MaxYear);

        var easter = EasterSunday(year);
        var days = new HashSet<DateOnly>
        {
            new(year, 1, 1),
            easter.AddDays(-2),
            easter.AddDays(1),
            new(year, 5, 1),
            easter.AddDays(39),
            easter.AddDays(50),
            new(year, 10, 3),
            new(year, 12, 25),
            new(year, 12, 26),
        };

        AddStateHolidays(days, year, region.State, easter);
        return days;
    }

    /// <summary>Calculates Easter Sunday in the Gregorian calendar (anonymous Gregorian algorithm).</summary>
    /// <param name="year">The year.</param>
    /// <returns>The date of Easter Sunday.</returns>
    public static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = ((19 * a) + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + (2 * e) + (2 * i) - h - k) % 7;
        var m = (a + (11 * h) + (22 * l)) / 451;
        var month = (h + l - (7 * m) + 114) / 31;
        var day = ((h + l - (7 * m) + 114) % 31) + 1;
        return new DateOnly(year, month, day);
    }

    private static void AddStateHolidays(HashSet<DateOnly> days, int year, string state, DateOnly easter)
    {
        AddIf(days, EpiphanyStates.Contains(state), new DateOnly(year, 1, 6));
        AddIf(days, (state == "BE" && year >= 2019) || (state == "MV" && year >= 2023), new DateOnly(year, 3, 8));
        AddIf(days, CorpusChristiStates.Contains(state), easter.AddDays(60));
        AddIf(days, state == "SL", new DateOnly(year, 8, 15));
        AddIf(days, state == "TH" && year >= 2019, new DateOnly(year, 9, 20));
        AddIf(days, IsReformationDay(year, state), new DateOnly(year, 10, 31));
        AddIf(days, AllSaintsStates.Contains(state), new DateOnly(year, 11, 1));
        AddIf(days, state == "SN", RepentanceDay(year));
    }

    private static bool IsReformationDay(int year, string state) =>
        year == 2017
        || ReformationStatesSince1990.Contains(state)
        || (year >= 2018 && ReformationStatesSince2018.Contains(state));

    /// <summary>Day of Repentance and Prayer: the Wednesday before 23 November.</summary>
    private static DateOnly RepentanceDay(int year)
    {
        var day = new DateOnly(year, 11, 22);
        while (day.DayOfWeek != DayOfWeek.Wednesday)
        {
            day = day.AddDays(-1);
        }

        return day;
    }

    private static void AddIf(HashSet<DateOnly> days, bool condition, DateOnly day)
    {
        if (condition)
        {
            days.Add(day);
        }
    }
}

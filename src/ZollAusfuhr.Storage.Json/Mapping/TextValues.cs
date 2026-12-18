using System.Globalization;

namespace ZollAusfuhr.Storage.Json.Mapping;

/// <summary>Parses and formats times and dates stored as text.</summary>
internal static class TextValues
{
    private const string TimeFormat = "HH:mm";
    private const string DateFormat = "yyyy-MM-dd";

    public static TimeOnly Time(string? value, TimeOnly fallback, string field) =>
        value is null ? fallback
        : TimeOnly.TryParseExact(value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time
        : throw new MappingException(field);

    public static DateOnly Date(string value, string field) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new MappingException(field);

    public static string Format(TimeOnly time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);

    public static string Format(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);
}

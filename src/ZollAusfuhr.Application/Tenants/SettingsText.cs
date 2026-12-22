using System.Globalization;
using System.Text.RegularExpressions;

namespace ZollAusfuhr.Application.Tenants;

/// <summary>
/// How numbers, times, days and lists of the settings are written as text: in the settings dialog and in the audit. German forms. A number with
/// a point is only accepted where the points separate thousands, so that „0.05“ is never read as 5.
/// </summary>
public static partial class SettingsText
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly string[] TimeFormats = ["H:mm", "HH:mm"];
    private static readonly string[] DayFormats = ["d.M.yyyy", "dd.MM.yyyy"];
    private static readonly char[] LineBreaks = ['\r', '\n'];

    /// <summary>Writes a number.</summary>
    /// <param name="value">The number.</param>
    /// <returns>The text, e.g. <c>0,05</c>.</returns>
    public static string Number(decimal value) => value.ToString("0.############", German);

    /// <summary>Reads a number with a decimal comma.</summary>
    /// <param name="text">The text, e.g. <c>6.000</c> or <c>0,05</c>.</param>
    /// <param name="value">The number.</param>
    /// <returns>Whether the text is a number.</returns>
    public static bool TryNumber(string text, out decimal value)
    {
        ArgumentNullException.ThrowIfNull(text);
        value = 0m;
        var trimmed = text.Trim();
        return NumberPattern().IsMatch(trimmed)
            && decimal.TryParse(trimmed, NumberStyles.AllowLeadingSign | NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, German, out value);
    }

    /// <summary>Reads a whole number.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The number.</param>
    /// <returns>Whether the text is a whole number.</returns>
    public static bool TryWholeNumber(string text, out int value)
    {
        ArgumentNullException.ThrowIfNull(text);
        return int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, German, out value);
    }

    /// <summary>Writes a time of day.</summary>
    /// <param name="value">The time.</param>
    /// <returns>The text, e.g. <c>11:30</c>.</returns>
    public static string Time(TimeOnly value) => value.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Reads a time of day.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The time.</param>
    /// <returns>Whether the text is a time.</returns>
    public static bool TryTime(string text, out TimeOnly value)
    {
        ArgumentNullException.ThrowIfNull(text);
        return TimeOnly.TryParseExact(text.Trim(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    /// <summary>Writes a day.</summary>
    /// <param name="value">The day.</param>
    /// <returns>The text, e.g. <c>24.12.2027</c>.</returns>
    public static string Day(DateOnly value) => value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    /// <summary>Reads a day.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The day.</param>
    /// <returns>Whether the text is a day.</returns>
    public static bool TryDay(string text, out DateOnly value)
    {
        ArgumentNullException.ThrowIfNull(text);
        return DateOnly.TryParseExact(text.Trim(), DayFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out value);
    }

    /// <summary>Splits a list that is entered one entry per line; empty lines do not count.</summary>
    /// <param name="text">The text of the box.</param>
    /// <returns>The entries without surrounding white space.</returns>
    public static string[] Lines(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Split(LineBreaks, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    [GeneratedRegex(@"^-?(\d+|[1-9]\d{0,2}(\.\d{3})+)(,\d+)?$")]
    private static partial Regex NumberPattern();
}

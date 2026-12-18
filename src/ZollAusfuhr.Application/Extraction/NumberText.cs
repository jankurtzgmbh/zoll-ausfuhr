using System.Globalization;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Reads numbers as printed in documents. Strict: a text that is not clearly a number is rejected.</summary>
internal static class NumberText
{
    public static decimal? Parse(string text, DecimalSeparator separator)
    {
        var (grouping, point) = separator == DecimalSeparator.Comma ? ('.', ',') : (',', '.');
        var value = text.Trim();
        var negative = value.StartsWith('-');
        if (negative)
        {
            value = value[1..];
        }

        var parts = value.Split(point);
        if (parts.Length > 2 || !IsWholeNumber(parts[0], grouping) || (parts.Length == 2 && !AreDigits(parts[1])))
        {
            return null;
        }

        var digits = parts[0].Replace(grouping.ToString(), string.Empty, StringComparison.Ordinal);
        var plain = parts.Length == 2 ? digits + "." + parts[1] : digits;
        return decimal.TryParse(plain, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? (negative ? -number : number)
            : null;
    }

    private static bool IsWholeNumber(string text, char grouping)
    {
        var groups = text.Split(grouping);
        if (groups.Length == 1)
        {
            return AreDigits(text);
        }

        return groups[0].Length is >= 1 and <= 3
            && AreDigits(groups[0])
            && groups.Skip(1).All(group => group.Length == 3 && AreDigits(group));
    }

    private static bool AreDigits(string text) => text.Length > 0 && text.All(char.IsAsciiDigit);
}

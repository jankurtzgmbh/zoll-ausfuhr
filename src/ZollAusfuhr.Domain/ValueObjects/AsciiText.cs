namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>Culture-independent character checks for identifier formats.</summary>
internal static class AsciiText
{
    public static bool AreDigits(string value) => value.Length > 0 && value.All(char.IsAsciiDigit);

    public static bool AreUpperLetters(string value) => value.Length > 0 && value.All(char.IsAsciiLetterUpper);

    public static bool AreLettersOrDigits(string value) => value.Length > 0 && value.All(char.IsAsciiLetterOrDigit);

    public static string Normalize(string? value) => (value ?? string.Empty).Trim();
}

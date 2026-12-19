using System.Globalization;
using System.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Resources;

/// <summary>German texts of the desktop application (DesktopText.resx). Forms take every text from here, never from literals.</summary>
public static class DesktopText
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly ResourceManager Resources = new("ZollAusfuhr.Desktop.Presentation.Resources.DesktopText", typeof(DesktopText).Assembly);

    /// <summary>Gets the text with the key <paramref name="key"/>.</summary>
    public static string Get(string key) =>
        Resources.GetString(key, German) ?? throw new InvalidOperationException($"Missing desktop text '{key}'.");

    /// <summary>Gets the text with the key <paramref name="key"/>, or <see langword="null"/> if there is none.</summary>
    public static string? Find(string key) => Resources.GetString(key, German);

    /// <summary>Gets the text with the key <paramref name="key"/> and fills in <paramref name="arguments"/>.</summary>
    public static string Format(string key, params object[] arguments) => string.Format(German, Get(key), arguments);
}

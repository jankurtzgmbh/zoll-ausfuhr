using System.Globalization;
using System.Resources;

namespace ZollAusfuhr.Cli.Resources;

/// <summary>German texts of the command line (CliText.resx).</summary>
internal static class CliText
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");
    private static readonly ResourceManager Resources = new("ZollAusfuhr.Cli.Resources.CliText", typeof(CliText).Assembly);

    public static string Get(string key) =>
        Resources.GetString(key, German) ?? throw new InvalidOperationException($"Missing CLI text '{key}'.");

    public static string Format(string key, params object[] arguments) => string.Format(German, Get(key), arguments);
}

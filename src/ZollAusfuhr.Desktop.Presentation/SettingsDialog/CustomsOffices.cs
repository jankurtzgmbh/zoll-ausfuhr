using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Desktop.Presentation.SettingsDialog;

/// <summary>The customs offices of the global catalogue as pick list, and the name of an office.</summary>
internal static class CustomsOffices
{
    public static IReadOnlyList<SettingsChoice> Choices(GlobalSettings global) =>
        [.. global.CustomsOffices.OrderBy(office => office.Key, StringComparer.Ordinal).Select(office => new SettingsChoice(office.Key, DesktopText.Format("Settings_CodeAndName", office.Key, office.Value)))];

    public static string Hint(GlobalSettings global, string number) =>
        global.CustomsOffices.TryGetValue(number.Trim().ToUpperInvariant(), out var name) ? name : DesktopText.Get("Settings_CustomsOfficeHint");
}

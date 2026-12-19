using System.Text.Json;

namespace ZollAusfuhr.Desktop.Presentation.Settings;

/// <summary>The JSON form of <see cref="DesktopSettings"/>. Unknown properties are ignored so that a newer version's file can be read, but are lost when this version writes.</summary>
public static class DesktopSettingsJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>Reads settings from JSON text.</summary>
    /// <param name="json">The content of the file, or <see langword="null"/> if there is none.</param>
    /// <returns>The settings; the defaults if the text is empty, damaged or not a JSON object.</returns>
    public static DesktopSettings Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new DesktopSettings();
        }

        try
        {
            var settings = JsonSerializer.Deserialize<DesktopSettings>(json, Options) ?? new DesktopSettings();
            return string.IsNullOrWhiteSpace(settings.LastTenant) ? settings with { LastTenant = null } : settings;
        }
        catch (JsonException)
        {
            return new DesktopSettings();
        }
    }

    /// <summary>Writes settings as JSON text.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The text of the file.</returns>
    public static string Write(DesktopSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return JsonSerializer.Serialize(settings, Options);
    }
}

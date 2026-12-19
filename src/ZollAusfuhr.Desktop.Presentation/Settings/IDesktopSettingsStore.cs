namespace ZollAusfuhr.Desktop.Presentation.Settings;

/// <summary>Reads and writes <see cref="DesktopSettings"/>. Remembering is a convenience: neither method ever fails the application.</summary>
public interface IDesktopSettingsStore
{
    /// <summary>Reads the settings. A missing, unreadable or damaged file gives the defaults.</summary>
    /// <returns>The settings.</returns>
    DesktopSettings Load();

    /// <summary>Writes the settings. If that is not possible (read-only profile, full disk) the settings are simply not remembered.</summary>
    /// <param name="settings">The settings.</param>
    void Save(DesktopSettings settings);
}

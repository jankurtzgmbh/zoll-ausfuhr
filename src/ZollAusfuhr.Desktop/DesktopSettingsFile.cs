using ZollAusfuhr.Desktop.Presentation.Settings;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// The settings of the user in <c>%APPDATA%\Zoll-Ausfuhr\desktop.json</c> (specification 3.4). Only the file access is here, the content
/// is <see cref="DesktopSettingsJson"/>. What cannot be read or written is simply not remembered: a convenience never stops the work.
/// </summary>
internal sealed class DesktopSettingsFile(string path) : IDesktopSettingsStore
{
    /// <summary>Gets the file of the current user.</summary>
    public static DesktopSettingsFile ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zoll-Ausfuhr", "desktop.json"));

    /// <inheritdoc/>
    public DesktopSettings Load()
    {
        try
        {
            return DesktopSettingsJson.Parse(File.Exists(path) ? File.ReadAllText(path) : null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new DesktopSettings();
        }
    }

    /// <inheritdoc/>
    public void Save(DesktopSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            // Written beside the file and moved over it, so that a crash never leaves a half-written file.
            var temporary = path + ".tmp";
            File.WriteAllText(temporary, DesktopSettingsJson.Write(settings));
            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Not remembered; the application does not depend on it.
        }
    }
}

using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Startup;

namespace ZollAusfuhr.Desktop.Presentation.Shell;

/// <summary>Computes what the main window shows. In this first step: title, empty state and the status of the configuration.</summary>
public static class MainWindowPresenter
{
    /// <summary>Builds the state of the main window right after the start.</summary>
    /// <param name="options">What the application was started with.</param>
    /// <param name="version">The version of the application, e.g. <c>0.3.0</c>.</param>
    public static MainWindowState Initial(StartupOptions options, string version)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);

        var (status, problem) = options.ConfigStatus switch
        {
            ConfigFolderStatus.Found => (DesktopText.Format("Main_ConfigFound", options.ConfigRoot!), false),
            ConfigFolderStatus.FolderMissing => (DesktopText.Format("Main_ConfigFolderMissing", options.ConfigRoot!), true),
            _ => (DesktopText.Format("Main_ConfigNotSet", StartupOptions.ConfigOption, StartupOptions.ConfigVariable), true),
        };
        if (options.UnknownOptions.Count > 0)
        {
            status += " " + DesktopText.Format("Main_UnknownOptions", string.Join(", ", options.UnknownOptions));
            problem = true;
        }

        return new MainWindowState
        {
            WindowTitle = DesktopText.Format("Main_WindowTitle", version),
            HeaderTitle = DesktopText.Get("App_Name"),
            EmptyHeading = DesktopText.Get("Main_EmptyHeading"),
            EmptyText = DesktopText.Get("Main_EmptyText"),
            StatusText = status,
            StatusIsProblem = problem,
            VersionText = DesktopText.Format("Main_Version", version),
        };
    }
}

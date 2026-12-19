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

        // The visible text names the problem and the next step; technical names (options, variables) go into the tooltip only.
        var howTo = DesktopText.Format("Main_ConfigHowTo", StartupOptions.ConfigOption, StartupOptions.ConfigVariable);
        var (status, problem) = options.ConfigStatus switch
        {
            ConfigFolderStatus.Found => (DesktopText.Format("Main_ConfigFound", options.ConfigRoot!), false),
            ConfigFolderStatus.FolderMissing => (DesktopText.Format("Main_ConfigFolderMissing", options.ConfigRoot!), true),
            _ => (DesktopText.Get("Main_ConfigNotSet"), true),
        };
        var toolTip = problem ? status + Environment.NewLine + howTo : status;
        if (options.UnknownOptions.Count > 0)
        {
            status = DesktopText.Get("Main_UnknownOptions") + " " + status;
            toolTip += Environment.NewLine + DesktopText.Format("Main_UnknownOptionsDetail", string.Join(", ", options.UnknownOptions));
            problem = true;
        }

        return new MainWindowState
        {
            WindowTitle = DesktopText.Format("Main_WindowTitle", version),
            HeaderTitle = DesktopText.Get("App_Name"),
            EmptyHeading = DesktopText.Get("Main_EmptyHeading"),
            EmptyText = DesktopText.Get("Main_EmptyText"),
            StatusText = status,
            StatusToolTip = toolTip,
            StatusIsProblem = problem,
            VersionText = DesktopText.Format("Main_Version", version),
        };
    }
}

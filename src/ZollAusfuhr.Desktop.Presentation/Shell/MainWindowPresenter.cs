using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.Shell;

/// <summary>Computes what the main window shows: title, header with the tenant, empty state and the status of the configuration.</summary>
public static class MainWindowPresenter
{
    /// <summary>Builds the state of the main window right after the start.</summary>
    /// <param name="options">What the application was started with.</param>
    /// <param name="version">The version of the application, e.g. <c>0.3.0</c>.</param>
    /// <param name="tenant">The tenant that is open, or <see langword="null"/> if none is (no configuration folder).</param>
    public static MainWindowState Initial(StartupOptions options, string version, ActiveTenant? tenant = null)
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

        var title = tenant is null
            ? DesktopText.Format("Main_WindowTitle", version)
            : DesktopText.Format("Main_WindowTitleTenant", version, tenant.DisplayName, tenant.Id);
        return new MainWindowState
        {
            WindowTitle = title,
            HeaderTitle = tenant?.DisplayName ?? DesktopText.Get("App_Name"),
            Tenant = tenant,
            TenantSubtitle = tenant is null ? string.Empty : Subtitle(tenant),
            TenantSubtitleIsProblem = tenant?.LogoProblem is not null,
            SwitchTenantText = DesktopText.Get("Tenant_Switch"),
            SwitchTenantToolTip = DesktopText.Get("Tenant_SwitchToolTip"),
            EmptyHeading = DesktopText.Get(tenant is null ? "Main_NoTenantHeading" : "Main_EmptyHeading"),
            EmptyText = DesktopText.Get(tenant is null ? "Main_NoTenantText" : "Main_EmptyText"),
            StatusText = status,
            StatusToolTip = toolTip,
            StatusIsProblem = problem,
            VersionText = DesktopText.Format("Main_Version", version),
        };
    }

    // The code, and a rejected logo with symbol and words (never colour alone).
    private static string Subtitle(ActiveTenant tenant) => tenant.LogoProblem is null
        ? tenant.Id
        : DesktopText.Format("Tenant_HeaderLogoProblem", tenant.Id, DesktopText.Get("Symbol_Problem"), DesktopText.Get("Tenant_LogoRejected"));
}

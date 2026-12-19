using ZollAusfuhr.Desktop;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>
/// The states of every screen that the UI review looks at (plan section 6.2): empty, normal, a lot of data, errors.
/// Only synthetic values (invented tenants and logos, placeholder paths); never real data.
/// </summary>
internal static class Scenarios
{
    private const string Version = "0.3.0-dev";

    public static IReadOnlyList<Scenario> All { get; } =
    [
        MainWindow("main-config-found-1280x720.png", MinimumSize, Started("--config", @"C:\Zoll-Ausfuhr\config")),
        MainWindow("main-config-found-1600x900.png", new Size(1600, 900), Started("--config", @"C:\Zoll-Ausfuhr\config")),
        MainWindow("main-config-not-set-1280x720.png", MinimumSize, Started()),
        MainWindow(
            "main-config-missing-long-path-1280x720.png",
            MinimumSize,
            Started(
                "--config",
                @"\\fileserver\abteilung\versand\ausfuhr\zoll-ausfuhr\konfiguration\mandanten\gemeinsam\nicht-vorhanden\noch-ein-ordner\config",
                "--unbekannt")),

        // Tenant selection: with a wide logo and without a logo; portrait, square, a long name, a rejected logo, an unreadable tenant.
        Selection("tenant-selection-two-1280x720.png", MinimumSize, Normal(Tile("MUSTER", "Muster Möbel GmbH", SampleLogos.Wide()), Tile("PROBE", "Probe Textil KG"))),
        Selection(
            "tenant-selection-shapes-and-problems-1280x720.png",
            MinimumSize,
            Normal(
                Tile("BEISPIEL", "Beispiel Werkzeuge AG", SampleLogos.Portrait()),
                Tile("MUSTER", "Muster Möbel GmbH", SampleLogos.Wide()),
                Tile("QUADRAT", "Quadrat Handels- und Vertriebsgesellschaft mit beschränkter Haftung", SampleLogos.Square()),
                Problem("PROBE", "Probe Textil KG", rejectedLogo: true),
                Unreadable("ZZ_ALT"))),
        Selection(
            "tenant-selection-notice-1280x720.png",
            MinimumSize,
            Normal(Tile("MUSTER", "Muster Möbel GmbH", SampleLogos.Wide())) with
            {
                Notice = DesktopText.Format("Tenant_CannotOpen", "STERN", "„tenants/STERN/tenant.json“ wurde nicht gefunden."),
            }),
        Selection("tenant-selection-loading-1280x720.png", MinimumSize, TenantSelectionPresenter.Loading(Version, switching: false)),
        Selection(
            "tenant-selection-none-1280x720.png",
            MinimumSize,
            TenantSelectionPresenter.Loading(Version, switching: true) with
            {
                Message = DesktopText.Get("Tenant_None"),
                MessageIsProblem = true,
                IsLoading = false,
            }),

        // Main window with the tenant in the header: wide, square and portrait logo, no logo, rejected logo.
        Tenant("main-tenant-wide-logo-1280x720.png", MinimumSize, "MUSTER", "Muster Möbel GmbH", SampleLogos.Wide()),
        Tenant("main-tenant-square-logo-1280x720.png", MinimumSize, "QUADRAT", "Quadrat GmbH", SampleLogos.Square()),
        Tenant("main-tenant-portrait-logo-1280x720.png", MinimumSize, "BEISPIEL", "Beispiel Werkzeuge AG", SampleLogos.Portrait()),
        Tenant("main-tenant-no-logo-1280x720.png", MinimumSize, "PROBE", "Probe Textil KG", logo: null),
        Tenant(
            "main-tenant-logo-rejected-1280x720.png", MinimumSize, "PROBE", "Probe Textil KG", logo: null,
            logoProblem: "Das Logo ist größer als 1 MB."),
        Tenant(
            "main-tenant-long-name-1280x720.png", MinimumSize, "QUADRAT",
            "Quadrat Handels- und Vertriebsgesellschaft mit beschränkter Haftung und Compagnie", SampleLogos.Wide()),
    ];

    private static Size MinimumSize => new(1280, 720);

    // Every folder that does not contain "nicht-vorhanden" counts as existing, so the scenarios do not depend on the machine.
    private static StartupOptions Started(params string[] args) =>
        StartupOptions.Parse(args, _ => null, path => !path.Contains("nicht-vorhanden", StringComparison.Ordinal));

    private static Scenario MainWindow(string fileName, Size size, StartupOptions options) =>
        new(fileName, size, () => new MainForm(MainWindowPresenter.Initial(options, Version)));

    private static Scenario Tenant(string fileName, Size size, string id, string name, LogoView? logo, string? logoProblem = null) =>
        new(
            fileName,
            size,
            () => new MainForm(MainWindowPresenter.Initial(
                Started("--config", @"C:\Zoll-Ausfuhr\config"), Version, new ActiveTenant { Id = id, DisplayName = name, Logo = logo, LogoProblem = logoProblem })));

    private static Scenario Selection(string fileName, Size size, TenantSelectionState state) =>
        new(fileName, size, () => new TenantSelectionForm(state));

    private static TenantSelectionState Normal(params TenantTileState[] tiles) => new()
    {
        WindowTitle = DesktopText.Format("Tenant_SelectWindowTitle", Version),
        Heading = DesktopText.Get("Tenant_SelectHeading"),
        Text = DesktopText.Get("Tenant_SelectText"),
        CancelButton = DesktopText.Get("Tenant_CancelExit"),
        Tiles = tiles,
        InitialId = tiles.FirstOrDefault(t => t.IsEnabled)?.Id,
    };

    private static TenantTileState Tile(string id, string name, LogoView? logo = null) => new()
    {
        Id = id,
        DisplayName = name,
        Tenant = new ActiveTenant { Id = id, DisplayName = name, Logo = logo },
        ToolTip = name,
        AccessibleName = DesktopText.Format("Tenant_TileAccessible", name, id),
    };

    private static TenantTileState Problem(string id, string name, bool rejectedLogo)
    {
        var detail = DesktopText.Get("Logo_TooLarge");
        return new TenantTileState
        {
            Id = id,
            DisplayName = name,
            Tenant = new ActiveTenant { Id = id, DisplayName = name, LogoProblem = rejectedLogo ? detail : null },
            Note = DesktopText.Get("Tenant_LogoRejected"),
            HasProblem = true,
            Detail = detail,
            ToolTip = name + Environment.NewLine + detail,
            AccessibleName = DesktopText.Format("Tenant_TileAccessibleWithNote", name, id, DesktopText.Get("Tenant_LogoRejected")),
        };
    }

    private static TenantTileState Unreadable(string id) => new()
    {
        Id = id,
        DisplayName = id,
        Note = DesktopText.Get("Tenant_Unreadable"),
        HasProblem = true,
        Detail = "„tenants/ZZ_ALT/tenant.json“ hat die Dateiversion 9.",
        ToolTip = id,
        AccessibleName = DesktopText.Format("Tenant_TileAccessibleWithNote", id, id, DesktopText.Get("Tenant_Unreadable")),
    };
}

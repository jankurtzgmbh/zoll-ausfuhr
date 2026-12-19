using ZollAusfuhr.Desktop;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>
/// The states of every screen that the UI review looks at (plan section 6.2): empty, normal, a lot of data, errors.
/// Only synthetic values (sample configuration, placeholder paths); never real data.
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
    ];

    private static Size MinimumSize => new(1280, 720);

    // Every folder that does not contain "nicht-vorhanden" counts as existing, so the scenarios do not depend on the machine.
    private static StartupOptions Started(params string[] args) =>
        StartupOptions.Parse(args, _ => null, path => !path.Contains("nicht-vorhanden", StringComparison.Ordinal));

    private static Scenario MainWindow(string fileName, Size size, StartupOptions options) =>
        new(fileName, size, () => new MainForm(MainWindowPresenter.Initial(options, Version)));
}

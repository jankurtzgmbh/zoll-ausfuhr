using System.Globalization;
using ZollAusfuhr.Composition;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;

namespace ZollAusfuhr.Desktop;

/// <summary>Entry point and composition root of the desktop application.</summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // The user interface is German, also on Windows installations with another display language.
        var german = CultureInfo.GetCultureInfo("de-DE");
        CultureInfo.DefaultThreadCurrentCulture = german;
        CultureInfo.DefaultThreadCurrentUICulture = german;
        CultureInfo.CurrentCulture = german;
        CultureInfo.CurrentUICulture = german;

        // Per-monitor DPI (PerMonitorV2), visual styles and Segoe UI 9 pt come from the project file.
        ApplicationConfiguration.Initialize();

        // Last line of defence: an unexpected error shows a German dialog instead of the crash window of Windows.
        System.Windows.Forms.Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        System.Windows.Forms.Application.ThreadException += (_, e) => ErrorDialog.Show(e.Exception, canContinue: true);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            ErrorDialog.Show(e.ExceptionObject as Exception ?? new InvalidOperationException(e.ExceptionObject?.ToString()), canContinue: false);

        try
        {
            var options = StartupOptions.Parse(args, Environment.GetEnvironmentVariable, Directory.Exists);
            using var services = DesktopHost.Build(options);
            using var form = new MainForm(MainWindowPresenter.Initial(options, AppVersion.Current));
            System.Windows.Forms.Application.Run(form);
            return 0;
        }
#pragma warning disable CA1031 // The composition root catches everything that escaped, by design (coding guidelines 4).
        catch (Exception exception)
#pragma warning restore CA1031
        {
            ErrorDialog.Show(exception, canContinue: false);
            return 1;
        }
    }
}

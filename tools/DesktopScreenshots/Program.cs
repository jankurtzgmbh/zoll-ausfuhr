using System.Drawing.Imaging;
using System.Globalization;
using ZollAusfuhr.Tools.DesktopScreenshots;

// Saves a PNG of every form in every state of Scenarios.All, for the UI review (docs/ui-guidelines.md 7.2).
// Usage: DesktopScreenshots <output folder>
if (args.Length != 1)
{
    await Console.Error.WriteLineAsync("Usage: DesktopScreenshots <output folder>");
    return 2;
}

var german = CultureInfo.GetCultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = german;
CultureInfo.DefaultThreadCurrentUICulture = german;

var output = Directory.CreateDirectory(args[0]);
var failures = 0;
var thread = new Thread(() =>
{
    // The same settings as the desktop application (its project file): per-monitor DPI, visual styles, Segoe UI 9 pt.
    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    Application.SetDefaultFont(new Font("Segoe UI", 9f));
    foreach (var scenario in Scenarios.All)
    {
        try
        {
            Capture(scenario, Path.Combine(output.FullName, scenario.FileName));
            Console.WriteLine(scenario.FileName);
        }
#pragma warning disable CA1031 // Every scenario is tried; the exit code reports the failures.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            Console.Error.WriteLine($"{scenario.FileName}: {exception}");
            failures++;
        }
    }
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();
return failures == 0 ? 0 : 1;

static void Capture(Scenario scenario, string path)
{
    using var form = scenario.CreateForm();
    form.StartPosition = FormStartPosition.Manual;
    form.Location = new Point(0, 0);
    form.ShowInTaskbar = false;
    form.Size = form.LogicalToDeviceUnits(scenario.Size);
    form.Show();
    Application.DoEvents();
    using var bitmap = new Bitmap(form.Width, form.Height);
    form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
    bitmap.Save(path, ImageFormat.Png);
    form.Close();
}

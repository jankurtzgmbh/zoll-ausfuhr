using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class MainFormTests
{
    public static TheoryData<string, StartupOptions> States => new()
    {
        { "found", new StartupOptions { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found } },
        { "not set", new StartupOptions { ConfigStatus = ConfigFolderStatus.NotSet } },
        {
            "missing, unknown option",
            new StartupOptions { ConfigRoot = @"C:\missing", ConfigStatus = ConfigFolderStatus.FolderMissing, UnknownOptions = ["--x"] }
        },
    };

    [Theory]
    [MemberData(nameof(States))]
    public void FormIsBuiltWithoutError(string name, StartupOptions options)
    {
        Sta.Run(() =>
        {
            using var form = new MainForm(MainWindowPresenter.Initial(options, "0.3.0"));
            form.CreateControl();
            form.PerformLayout();

            form.Text.ShouldBe("Zoll-Ausfuhr 0.3.0", name);
        });
    }

    [Theory]
    [MemberData(nameof(States))]
    public void EveryControlHasAnAccessibleName(string name, StartupOptions options)
    {
        Sta.Run(() =>
        {
            using var form = new MainForm(MainWindowPresenter.Initial(options, "0.3.0"));

            var unnamed = AllControls(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).Select(c => c.Name).ToList();

            unnamed.ShouldBeEmpty(name);
        });
    }

    [Fact]
    public void ProblemSymbolIsShownOnlyWithAProblem()
    {
        Sta.Run(() =>
        {
            var found = new StartupOptions { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };
            var notSet = new StartupOptions { ConfigStatus = ConfigFolderStatus.NotSet };

            SymbolVisible(found).ShouldBeFalse();
            SymbolVisible(notSet).ShouldBeTrue();
        });
    }

    [Fact]
    public void WindowIsAtLeastTheMinimumSizeOfTheGuidelines()
    {
        Sta.Run(() =>
        {
            using var form = new MainForm(MainWindowPresenter.Initial(new StartupOptions(), "0.3.0"));

            form.MinimumSize.Width.ShouldBeGreaterThanOrEqualTo(1280);
            form.MinimumSize.Height.ShouldBeGreaterThanOrEqualTo(720);
        });
    }

    // A control reports Visible only while its form is shown, so the form is shown invisibly for a moment.
    private static bool SymbolVisible(StartupOptions options)
    {
        using var form = new MainForm(MainWindowPresenter.Initial(options, "0.3.0")) { Opacity = 0, ShowInTaskbar = false };
        form.Show();
        var visible = Find(form, "statusSymbol").Visible;
        form.Close();
        return visible;
    }

    private static Control Find(Control root, string name) => AllControls(root).Single(c => c.Name == name);

    private static IEnumerable<Control> AllControls(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var descendant in AllControls(child))
            {
                yield return descendant;
            }
        }
    }
}

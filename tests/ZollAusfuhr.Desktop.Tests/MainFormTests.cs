using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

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
    public void WindowAsksForTheMinimumSizeOfTheGuidelines()
    {
        // The requested size is checked, not the window's: Windows lowers the minimum on a smaller screen (the CI machine has 1024 x 768).
        MainForm.MinimumLogicalSize.Width.ShouldBeGreaterThanOrEqualTo(1280);
        MainForm.MinimumLogicalSize.Height.ShouldBeGreaterThanOrEqualTo(720);
    }

    [Fact]
    public void HeaderShowsLogoNameAndCodeOfTheTenantAndTheSwitchButton()
    {
        Sta.Run(() =>
        {
            var tenant = new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH", Logo = TestLogos.Png(800, 100) };
            using var form = ControlTree.ShowInvisibly(new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", tenant)));

            Find(form, "headerTitle").Text.ShouldBe("Muster Möbel GmbH");
            Find(form, "headerSubtitle").Text.ShouldBe("MUSTER");
            var logo = (LogoBox)Find(form, "headerLogo");
            logo.IsDecoded.ShouldBeTrue();
            // 8:1 is wide: limited by the width of 200 logical pixels, not by the height of 48.
            logo.GetPreferredSize(Size.Empty).Width.ShouldBe(form.LogicalToDeviceUnits(200));
            logo.Width.ShouldBeGreaterThan(0);
            logo.Visible.ShouldBeTrue();
            Find(form, "switchTenant").Text.ShouldBe("Mandant wechseln …");
            AllControls(form).Where(c => string.IsNullOrWhiteSpace(c.AccessibleName)).ShouldBeEmpty();
        });
    }

    [Fact]
    public void WithoutALogoThereIsNoLogoBox()
    {
        Sta.Run(() =>
        {
            using var form = new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", new ActiveTenant { Id = "MUSTER", DisplayName = "Muster" }));

            AllControls(form).Any(c => c.Name == "headerLogo").ShouldBeFalse();
        });
    }

    [Fact]
    public void ADamagedLogoIsReportedInTheHeaderWithSymbolAndWords()
    {
        Sta.Run(() =>
        {
            var tenant = new ActiveTenant { Id = "MUSTER", DisplayName = "Muster", Logo = TestLogos.Damaged() };
            using var form = new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", tenant));

            AllControls(form).Any(c => c.Name == "headerLogo").ShouldBeFalse();
            Find(form, "headerSubtitle").Text.ShouldBe("MUSTER   ⚠ Logo nicht verwendbar");
        });
    }

    [Fact]
    public void WithoutATenantThereIsNoSwitchButton()
    {
        Sta.Run(() =>
        {
            using var form = new MainForm(MainWindowPresenter.Initial(Found, "0.3.0"));

            AllControls(form).Any(c => c.Name == "switchTenant").ShouldBeFalse();
        });
    }

    [Fact]
    public void ButtonAndShortcutAskForASwitch()
    {
        Sta.Run(() =>
        {
            using var form = ControlTree.ShowInvisibly(
                new MainForm(MainWindowPresenter.Initial(Found, "0.3.0", new ActiveTenant { Id = "MUSTER", DisplayName = "Muster" })));
            var requests = 0;
            form.SwitchTenantRequested += (_, _) => requests++;

            ((Button)Find(form, "switchTenant")).PerformClick();
            var message = default(Message);
            var handled = (bool)typeof(MainForm).GetMethod("ProcessCmdKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .Invoke(form, [message, Keys.Control | Keys.M])!;

            handled.ShouldBeTrue();
            requests.ShouldBe(2);
        });
    }

    private static StartupOptions Found { get; } = new() { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };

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

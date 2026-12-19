using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class MainWindowPresenterTests
{
    [Fact]
    public void TitleAndStatusBarShowTheVersion()
    {
        var state = MainWindowPresenter.Initial(Found(), "0.3.0");

        state.WindowTitle.ShouldBe("Zoll-Ausfuhr 0.3.0");
        state.VersionText.ShouldBe("Version 0.3.0");
        state.HeaderTitle.ShouldBe("Zoll-Ausfuhr");
    }

    [Fact]
    public void FoundConfigurationIsShownWithoutProblem()
    {
        var state = MainWindowPresenter.Initial(Found(), "0.3.0");

        state.StatusText.ShouldBe(@"Konfiguration: C:\config");
        state.StatusIsProblem.ShouldBeFalse();
    }

    [Fact]
    public void MissingConfigurationSaysHowToSetIt()
    {
        var state = MainWindowPresenter.Initial(new StartupOptions { ConfigStatus = ConfigFolderStatus.NotSet }, "0.3.0");

        state.StatusIsProblem.ShouldBeTrue();
        state.StatusText.ShouldContain("--config");
        state.StatusText.ShouldContain("ZOLLAUSFUHR_CONFIG");
    }

    [Fact]
    public void ConfigurationFolderThatDoesNotExistIsNamed()
    {
        var options = new StartupOptions { ConfigRoot = @"C:\missing", ConfigStatus = ConfigFolderStatus.FolderMissing };

        var state = MainWindowPresenter.Initial(options, "0.3.0");

        state.StatusIsProblem.ShouldBeTrue();
        state.StatusText.ShouldStartWith(@"Konfigurationsordner nicht gefunden: C:\missing");
    }

    [Fact]
    public void UnknownOptionsAreReported()
    {
        var options = Found() with { UnknownOptions = ["--tenant", "--x"] };

        var state = MainWindowPresenter.Initial(options, "0.3.0");

        state.StatusIsProblem.ShouldBeTrue();
        state.StatusText.ShouldEndWith("Unbekannte Startangabe nicht beachtet: --tenant, --x.");
    }

    [Fact]
    public void EmptyStateNamesTheNextStep()
    {
        var state = MainWindowPresenter.Initial(Found(), "0.3.0");

        state.EmptyHeading.ShouldNotBeNullOrWhiteSpace();
        state.EmptyText.ShouldContain("Kommandozeile");
    }

    private static StartupOptions Found() => new() { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };
}

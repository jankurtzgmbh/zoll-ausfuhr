using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Shell;
using ZollAusfuhr.Desktop.Presentation.Startup;
using ZollAusfuhr.Desktop.Presentation.Tenants;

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
        state.StatusToolTip.ShouldBe(state.StatusText);
        state.StatusIsProblem.ShouldBeFalse();
    }

    [Fact]
    public void MissingConfigurationSaysHowToSetIt()
    {
        var state = MainWindowPresenter.Initial(new StartupOptions { ConfigStatus = ConfigFolderStatus.NotSet }, "0.3.0");

        state.StatusIsProblem.ShouldBeTrue();
        state.StatusText.ShouldBe("Kein Konfigurationsordner angegeben. Bitte das Programm mit Konfigurationsordner starten.");
        state.StatusText.ShouldNotContain("--config");
        state.StatusToolTip.ShouldContain("--config");
        state.StatusToolTip.ShouldContain("ZOLLAUSFUHR_CONFIG");
    }

    [Fact]
    public void ConfigurationFolderThatDoesNotExistIsNamed()
    {
        var options = new StartupOptions { ConfigRoot = @"C:\missing", ConfigStatus = ConfigFolderStatus.FolderMissing };

        var state = MainWindowPresenter.Initial(options, "0.3.0");

        state.StatusIsProblem.ShouldBeTrue();
        // The next step comes before the path, so that a long path cut with „…“ never hides it.
        state.StatusText.ShouldBe(@"Konfigurationsordner nicht gefunden, bitte Pfad prüfen: C:\missing");
    }

    [Fact]
    public void UnknownOptionsAreReported()
    {
        var options = Found() with { UnknownOptions = ["--tenant", "--x"] };

        var state = MainWindowPresenter.Initial(options, "0.3.0");

        state.StatusIsProblem.ShouldBeTrue();
        state.StatusText.ShouldStartWith("Eine Startangabe wurde nicht erkannt.");
        state.StatusText.ShouldNotContain("--tenant");
        state.StatusToolTip.ShouldEndWith("Nicht erkannte Startangaben: --tenant, --x");
    }

    [Fact]
    public void EmptyStateNamesTheNextStep()
    {
        var state = MainWindowPresenter.Initial(Found(), "0.3.0", new ActiveTenant { Id = "MUSTER", DisplayName = "Muster" });

        state.EmptyHeading.ShouldBe("Noch keine Rechnung geladen.");
        state.EmptyText.ShouldBe("PDF hierher ziehen oder mit Strg+O öffnen.");
    }

    [Fact]
    public void EmptyStateWithoutATenantSaysThatNothingCanBeLoaded()
    {
        var state = MainWindowPresenter.Initial(Found(), "0.3.0");

        state.EmptyHeading.ShouldBe("Kein Mandant geöffnet.");
        state.EmptyText.ShouldNotContain("Strg+O");
    }

    [Fact]
    public void WithoutATenantTheHeaderShowsTheProductName()
    {
        var state = MainWindowPresenter.Initial(Found(), "0.3.0");

        state.Tenant.ShouldBeNull();
        state.HeaderTitle.ShouldBe("Zoll-Ausfuhr");
        state.TenantSubtitle.ShouldBeEmpty();
        state.WindowTitle.ShouldBe("Zoll-Ausfuhr 0.3.0");
    }

    [Fact]
    public void TheHeaderShowsNameAndCodeOfTheTenant()
    {
        var tenant = new ActiveTenant { Id = "MUSTER", DisplayName = "Muster Möbel GmbH" };

        var state = MainWindowPresenter.Initial(Found(), "0.3.0", tenant);

        state.HeaderTitle.ShouldBe("Muster Möbel GmbH");
        state.TenantSubtitle.ShouldBe("MUSTER");
        state.TenantSubtitleIsProblem.ShouldBeFalse();
        state.WindowTitle.ShouldBe("Zoll-Ausfuhr 0.3.0 – Muster Möbel GmbH (MUSTER)");
        state.SwitchTenantText.ShouldBe("Mandant wechseln …");
        state.SwitchTenantToolTip.ShouldContain("Strg+M");
    }

    [Fact]
    public void ARejectedLogoIsReportedWithSymbolAndWords()
    {
        var tenant = new ActiveTenant { Id = "MUSTER", DisplayName = "Muster", LogoProblem = "Das Logo ist größer als 1 MB." };

        var state = MainWindowPresenter.Initial(Found(), "0.3.0", tenant);

        state.TenantSubtitle.ShouldBe("MUSTER   ⚠ Logo nicht verwendbar");
        state.TenantSubtitleIsProblem.ShouldBeTrue();
    }

    private static StartupOptions Found() => new() { ConfigRoot = @"C:\config", ConfigStatus = ConfigFolderStatus.Found };
}

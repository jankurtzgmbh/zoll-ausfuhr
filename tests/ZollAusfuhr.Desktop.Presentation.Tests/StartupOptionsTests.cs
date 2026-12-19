using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Startup;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class StartupOptionsTests
{
    private const string Folder = @"C:\Zoll-Ausfuhr\config";

    [Fact]
    public void ConfigOptionWinsOverTheEnvironmentVariable()
    {
        var options = Parse(["--config", Folder], environment: @"D:\other");

        options.ConfigRoot.ShouldBe(Folder);
        options.ConfigStatus.ShouldBe(ConfigFolderStatus.Found);
    }

    [Fact]
    public void EnvironmentVariableIsUsedWithoutOption()
    {
        var options = Parse([], environment: Folder);

        options.ConfigRoot.ShouldBe(Folder);
        options.ConfigStatus.ShouldBe(ConfigFolderStatus.Found);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NoFolderMeansNotSet(string? environment)
    {
        var options = Parse([], environment);

        options.ConfigRoot.ShouldBeNull();
        options.ConfigStatus.ShouldBe(ConfigFolderStatus.NotSet);
    }

    [Fact]
    public void FolderThatDoesNotExistIsReported()
    {
        var options = Parse(["--config", @"C:\missing"], environment: null);

        options.ConfigStatus.ShouldBe(ConfigFolderStatus.FolderMissing);
    }

    [Fact]
    public void OtherArgumentsAreFilesToOpenInTheirOrder()
    {
        var options = Parse([@"C:\in\b.pdf", "--config", Folder, @"C:\in\a.pdf"], environment: null);

        options.Files.ShouldBe([@"C:\in\b.pdf", @"C:\in\a.pdf"]);
    }

    [Fact]
    public void UnknownOptionsAreKeptNotDropped()
    {
        var options = Parse(["--tenant", "--config", Folder], environment: null);

        options.UnknownOptions.ShouldBe(["--tenant"]);
        options.Files.ShouldBeEmpty();
    }

    [Fact]
    public void TenantOptionGivesTheTenantToOpen()
    {
        var options = Parse(["--tenant", " MUSTER ", "--config", Folder], environment: null);

        options.Tenant.ShouldBe("MUSTER");
        options.UnknownOptions.ShouldBeEmpty();
        options.Files.ShouldBeEmpty();
    }

    [Fact]
    public void WithoutTenantOptionTheSelectionIsShown()
    {
        Parse(["--config", Folder], environment: null).Tenant.ShouldBeNull();
    }

    [Theory]
    [InlineData("--tenant")]
    public void TenantOptionWithoutValueIsUnknown(string option)
    {
        var options = Parse([option], environment: null);

        options.Tenant.ShouldBeNull();
        options.UnknownOptions.ShouldBe([option]);
    }

    [Fact]
    public void ConfigOptionWithoutValueIsUnknown()
    {
        var options = Parse(["--config"], environment: null);

        options.ConfigStatus.ShouldBe(ConfigFolderStatus.NotSet);
        options.UnknownOptions.ShouldBe(["--config"]);
    }

    private static StartupOptions Parse(string[] args, string? environment) =>
        StartupOptions.Parse(
            args,
            name => name == StartupOptions.ConfigVariable ? environment : null,
            path => !path.Contains("missing", StringComparison.Ordinal));
}

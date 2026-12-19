using Shouldly;
using Xunit;
using ZollAusfuhr.Composition;

namespace ZollAusfuhr.Cli.Tests;

public sealed class AppVersionTests
{
    [Fact]
    public void CurrentVersionIsSemanticAndHasNoBuildMetadata()
    {
        AppVersion.Current.ShouldNotContain("+");
        AppVersion.Current.ShouldMatch(@"^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$");
    }

    [Theory]
    [InlineData("0.5.1+abc123", "0.5.1")]
    [InlineData("0.5.1-rc.1+abc123", "0.5.1-rc.1")]
    [InlineData("0.5.1", "0.5.1")]
    [InlineData(null, "0.0.0-dev")]
    [InlineData("  ", "0.0.0-dev")]
    public void BuildMetadataIsRemoved(string? informational, string expected) =>
        AppVersion.FromInformationalVersion(informational).ShouldBe(expected);

    [Fact]
    public async Task VersionOptionPrintsTheVersion()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await CliApplication.RunAsync(["--version"], new CliConsole(output, error, _ => null), CancellationToken.None);

        exitCode.ShouldBe(ExitCodes.Ok);
        output.ToString().ShouldStartWith(AppVersion.Current);
    }
}

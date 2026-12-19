using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Settings;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class DesktopSettingsJsonTests
{
    [Fact]
    public void RoundTrips()
    {
        var text = DesktopSettingsJson.Write(new DesktopSettings { LastTenant = "MUSTER" });

        DesktopSettingsJson.Parse(text).LastTenant.ShouldBe("MUSTER");
        text.ShouldContain("\"lastTenant\"");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    [InlineData("\"text\"")]
    [InlineData("{\"lastTenant\": 5}")]
    public void MissingOrDamagedContentGivesTheDefaults(string? content)
    {
        DesktopSettingsJson.Parse(content).ShouldBe(new DesktopSettings());
    }

    [Fact]
    public void UnknownPropertiesAreIgnored()
    {
        DesktopSettingsJson.Parse("{\"lastTenant\":\"STERN\",\"windowWidth\":1600}").LastTenant.ShouldBe("STERN");
    }

    [Fact]
    public void BlankTenantCodeCountsAsNone()
    {
        DesktopSettingsJson.Parse("{\"lastTenant\":\"  \"}").LastTenant.ShouldBeNull();
    }
}

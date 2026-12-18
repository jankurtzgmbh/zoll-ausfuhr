using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Domain.Tests.Tenants;

public sealed class PreferenceSettingsTests
{
    [Theory]
    [InlineData(PreferenceMode.ApprovedExporter, true)]
    [InlineData(PreferenceMode.RegisteredExporter, true)]
    [InlineData(PreferenceMode.WithoutAuthorisation, true)]
    [InlineData(PreferenceMode.MovementCertificate, false)]
    [InlineData(PreferenceMode.None, false)]
    public void OnlyStatementModesRequireAText(PreferenceMode mode, bool required)
    {
        PreferenceSettings.RequiresStatement(mode).ShouldBe(required);
    }

    [Fact]
    public void StatementIsLookedUpByModeAndLanguage()
    {
        var settings = TenantSamples.Valid().Preference;

        PreferenceSettings.StatementKey(PreferenceMode.ApprovedExporter, "en").ShouldBe("ApprovedExporter.en");
        settings.StatementFor(PreferenceMode.WithoutAuthorisation, "en").ShouldBe("The exporter declares ...");
        settings.StatementFor(PreferenceMode.RegisteredExporter, "de").ShouldBeNull();
    }
}

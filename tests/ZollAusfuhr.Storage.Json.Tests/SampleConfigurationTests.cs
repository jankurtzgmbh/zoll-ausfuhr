using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Tenants;

namespace ZollAusfuhr.Storage.Json.Tests;

/// <summary>The public sample configuration (samples/config) must load and validate without findings.</summary>
public sealed class SampleConfigurationTests
{
    [Fact]
    public async Task SampleConfigurationValidatesClean()
    {
        using var folder = TempFolder.WithSamples();
        var service = new TenantService(Stores.Tenants(folder), Stores.Global(folder));

        var global = (await service.LoadGlobalSettingsAsync(CancellationToken.None)).Value;
        var reports = (await service.ValidateAsync(null, global.Settings, CancellationToken.None)).Value;

        global.Issues.ShouldBeEmpty();
        var report = reports.ShouldHaveSingleItem();
        report.Id.Value.ShouldBe("MUSTER");
        report.LoadError.ShouldBeNull();
        report.Issues.ShouldBeEmpty();
    }

    [Fact]
    public async Task SampleGlobalSettingsContainAllEuMembersAndFederalStates()
    {
        using var folder = TempFolder.WithSamples();

        var global = (await Stores.Global(folder).LoadAsync(CancellationToken.None)).Value.Value;

        global.EuMemberStates.Count.ShouldBe(27);
        global.FederalStates.Count.ShouldBe(16);
        global.ResolveCountryName("Schweiz").ShouldBe("CH");
    }
}

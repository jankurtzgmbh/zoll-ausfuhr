using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Application.Tenants;
using ZollAusfuhr.Application.Tests.Fakes;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Application.Tests.Tenants;

public sealed class TenantServiceTests
{
    private readonly InMemoryTenantRepository _tenants = new();

    [Fact]
    public async Task ValidatesAllTenantsInIdOrder()
    {
        _tenants.Tenants[Samples.Id("B")] = Samples.Tenant("B") with { DisplayName = "" };
        _tenants.Tenants[Samples.Id("A")] = Samples.Tenant("A");

        var reports = (await Service().ValidateAsync(null, Samples.Global(), CancellationToken.None)).Value;

        reports.Select(r => r.Id.Value).ShouldBe(["A", "B"]);
        reports[0].IsUsable.ShouldBeTrue();
        reports[0].DisplayName.ShouldBe("Muster Möbel GmbH");
        reports[1].IsUsable.ShouldBeFalse();
        reports[1].Issues.ShouldHaveSingleItem().Code.ShouldBe("TEN001");
    }

    [Fact]
    public async Task ReportsLoadErrorPerTenant()
    {
        var error = OperationError.Create(ErrorKind.Invalid, StorageMessageKeys.InvalidContent, "tenant.json", "x");
        _tenants.Broken[Samples.Id("X")] = error;

        var report = (await Service().ValidateAsync(Samples.Id("X"), Samples.Global(), CancellationToken.None)).Value.ShouldHaveSingleItem();

        report.LoadError.ShouldBe(error);
        report.IsUsable.ShouldBeFalse();
    }

    [Fact]
    public async Task PropagatesListError()
    {
        _tenants.ListError = OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, "tenants", "x");

        var result = await Service().ValidateAsync(null, Samples.Global(), CancellationToken.None);

        result.Error.ShouldBe(_tenants.ListError);
    }

    [Fact]
    public async Task WarningsDoNotMakeATenantUnusable()
    {
        _tenants.Tenants[Samples.Id("A")] = Samples.Tenant("A") with { Layouts = [] };

        var report = (await Service().ValidateAsync(null, Samples.Global(), CancellationToken.None)).Value.ShouldHaveSingleItem();

        report.Issues.ShouldHaveSingleItem().Severity.ShouldBe(Severity.Warning);
        report.IsUsable.ShouldBeTrue();
    }

    [Fact]
    public async Task GlobalSettingsAreValidatedOnLoad()
    {
        var storageIssue = Domain.Tenants.TenantIssues.LogoMissing.For("logo", "logo.png");
        var stored = new StoredDocument<GlobalSettings>(new GlobalSettings(), 3, [storageIssue]);

        var loaded = (await Service(stored).LoadGlobalSettingsAsync(CancellationToken.None)).Value;

        loaded.Issues.Select(i => i.Code).ShouldBe(["TEN035", "GLB006"]);
    }

    [Fact]
    public async Task GlobalSettingsLoadErrorIsReturned()
    {
        var error = OperationError.Create(ErrorKind.NotFound, StorageMessageKeys.NotFound, "global.json");

        var result = await Service(error).LoadGlobalSettingsAsync(CancellationToken.None);

        result.Error.ShouldBe(error);
    }

    private TenantService Service(Result<StoredDocument<GlobalSettings>>? global = null) =>
        new(_tenants, new InMemoryGlobalSettingsRepository(global ?? new StoredDocument<GlobalSettings>(Samples.Global(), 1, [])));
}

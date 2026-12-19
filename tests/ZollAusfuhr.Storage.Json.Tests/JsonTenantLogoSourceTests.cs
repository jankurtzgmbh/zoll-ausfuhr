using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class JsonTenantLogoSourceTests : IDisposable
{
    private static readonly TenantId Muster = TenantId.TryCreate("MUSTER").Value;
    private readonly TempFolder _folder = TempFolder.WithSamples();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task TenantWithoutLogoHasNone()
    {
        var result = await Source().ReadAsync(new Tenant(Muster), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeNull();
    }

    [Fact]
    public async Task ReadsTheFileInTheTenantFolder()
    {
        File.WriteAllBytes(Path.Combine(_folder.Path, "tenants", "MUSTER", "logo.png"), [1, 2, 3]);

        var result = await Source().ReadAsync(new Tenant(Muster) { Logo = "logo.png" }, CancellationToken.None);

        result.Value.ShouldBe([1, 2, 3]);
    }

    [Theory]
    [InlineData("fehlt.png")]
    [InlineData("..\\global.json")]
    [InlineData("C:\\Windows\\win.ini")]
    public async Task MissingFileAndNamesOutsideTheTenantFolderAreNotFound(string logo)
    {
        var result = await Source().ReadAsync(new Tenant(Muster) { Logo = logo }, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.NotFound);
    }

    [Fact]
    public async Task FileOverTheLimitIsNotRead()
    {
        File.WriteAllBytes(Path.Combine(_folder.Path, "tenants", "MUSTER", "big.png"), new byte[ITenantLogoSource.MaxBytes + 1]);
        File.WriteAllBytes(Path.Combine(_folder.Path, "tenants", "MUSTER", "limit.png"), new byte[ITenantLogoSource.MaxBytes]);

        var big = await Source().ReadAsync(new Tenant(Muster) { Logo = "big.png" }, CancellationToken.None);
        var limit = await Source().ReadAsync(new Tenant(Muster) { Logo = "limit.png" }, CancellationToken.None);

        big.Error!.Kind.ShouldBe(ErrorKind.TooLarge);
        limit.Value!.Length.ShouldBe(ITenantLogoSource.MaxBytes);
    }

    private JsonTenantLogoSource Source() => new(Stores.Options(_folder));
}

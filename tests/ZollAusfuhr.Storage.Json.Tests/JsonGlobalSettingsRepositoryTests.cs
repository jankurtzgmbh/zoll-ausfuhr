using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class JsonGlobalSettingsRepositoryTests
{
    [Fact]
    public async Task SaveAndLoadRoundTrip()
    {
        using var folder = new TempFolder();
        var repository = Stores.Global(folder);
        var settings = new GlobalSettings
        {
            EuMemberStates = ["DE"],
            CountryNames = new Dictionary<string, string> { ["Schweiz"] = "CH" },
            DeclarationConstants = new Dictionary<string, string> { ["example"] = "1" },
            Limits = new FormatLimits { MaxDeclarationItems = 50 },
        };

        (await repository.SaveAsync(settings, 0, CancellationToken.None)).Value.ShouldBe(1);
        var loaded = (await repository.LoadAsync(CancellationToken.None)).Value;

        loaded.Revision.ShouldBe(1);
        loaded.Value.EuMemberStates.ShouldBe(["DE"]);
        loaded.Value.ResolveCountryName("SCHWEIZ").ShouldBe("CH");
        loaded.Value.DeclarationConstants["example"].ShouldBe("1");
        loaded.Value.Limits.MaxDeclarationItems.ShouldBe(50);
        loaded.Value.Limits.InvoiceNumberMaxLength.ShouldBe(22);
        (await repository.SaveAsync(settings, 0, CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.Conflict);
    }

    [Fact]
    public async Task MissingFileIsNotFound()
    {
        using var folder = new TempFolder();

        (await Stores.Global(folder).LoadAsync(CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.NotFound);
    }

    [Fact]
    public async Task UnknownPropertyIsRejected()
    {
        using var folder = new TempFolder();
        folder.Write("global.json", """{"schemaVersion":1,"limits":{"maxItems":3}}""");

        (await Stores.Global(folder).LoadAsync(CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.Invalid);
    }
}

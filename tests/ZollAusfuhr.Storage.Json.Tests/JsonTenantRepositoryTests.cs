using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Storage.Json.Tests;

public sealed class JsonTenantRepositoryTests : IDisposable
{
    private static readonly TenantId Muster = TenantId.TryCreate("MUSTER").Value;
    private readonly TempFolder _folder = TempFolder.WithSamples();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task LoadsSampleTenantWithItsRevision()
    {
        var stored = (await Repository().LoadAsync(Muster, CancellationToken.None)).Value;

        stored.Revision.ShouldBe(1);
        stored.StorageIssues.ShouldBeEmpty();
        var tenant = stored.Value;
        tenant.CustomsSoftware.CompanyNumber.ShouldBe("999");
        tenant.Presentation.CutoffTime.ShouldBe(new TimeOnly(11, 30));
        tenant.Presentation.ClosureDays.ShouldContain(new DateOnly(2027, 12, 24));
        tenant.DestinationCountries[1].Transit.ShouldBe(["DK", "SE"]);
        tenant.DestinationCountries[0].Preference.ShouldBe(new DestinationPreference(PreferenceMode.WithoutAuthorisation, "de"));
        tenant.Preference.ValueThresholdEur.ShouldBe(6000m);
        tenant.Rules.LoadCarrierWeightKg.ShouldBe(20m);
    }

    [Fact]
    public async Task SaveIncrementsRevisionAndRoundTrips()
    {
        var repository = Repository();
        var tenant = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value;
        var changed = tenant with { DisplayName = "Muster Möbel AG", Presentation = tenant.Presentation with { CutoffTime = new TimeOnly(12, 15) } };

        var revision = await repository.SaveAsync(changed, 1, CancellationToken.None);
        var reloaded = (await repository.LoadAsync(Muster, CancellationToken.None)).Value;

        revision.Value.ShouldBe(2);
        reloaded.Revision.ShouldBe(2);
        reloaded.Value.DisplayName.ShouldBe("Muster Möbel AG");
        reloaded.Value.Presentation.CutoffTime.ShouldBe(new TimeOnly(12, 15));
        reloaded.Value.Rules.ShouldBe(tenant.Rules with { SpecialUnitHsPrefixes = reloaded.Value.Rules.SpecialUnitHsPrefixes });
        Directory.GetFiles(Path.GetDirectoryName(_folder.Write("probe.txt", ""))!, "*.tmp", SearchOption.AllDirectories).ShouldBeEmpty();
    }

    [Fact]
    public async Task DestinationStatementRoundTrips()
    {
        var repository = Repository();
        var tenant = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value;
        var first = tenant.DestinationCountries[0];
        var changed = tenant with
        {
            DestinationCountries = [first with { Preference = first.Preference! with { Statement = "Eigener Text" } }],
        };

        (await repository.SaveAsync(changed, 1, CancellationToken.None)).IsSuccess.ShouldBeTrue();
        var reloaded = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value;

        reloaded.DestinationCountries[0].Preference!.Statement.ShouldBe("Eigener Text");
    }

    [Fact]
    public async Task DestinationModeAboveTheThresholdRoundTrips()
    {
        var repository = Repository();
        var tenant = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value;
        var first = tenant.DestinationCountries[0];
        var changed = tenant with
        {
            DestinationCountries = [first with { Preference = first.Preference! with { AboveThresholdMode = PreferenceMode.RegisteredExporter } }],
            Preference = tenant.Preference with
            {
                Statements = new Dictionary<string, string>(tenant.Preference.Statements) { ["RegisteredExporter.de"] = "Der Ausführer (REX) erklärt ..." },
            },
        };

        (await repository.SaveAsync(changed, 1, CancellationToken.None)).IsSuccess.ShouldBeTrue();
        var reloaded = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value;

        reloaded.DestinationCountries[0].Preference!.AboveThresholdMode.ShouldBe(PreferenceMode.RegisteredExporter);
    }

    [Fact]
    public async Task SaveWithStaleRevisionIsAConflict()
    {
        var repository = Repository();
        var tenant = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value;
        (await repository.SaveAsync(tenant, 1, CancellationToken.None)).IsSuccess.ShouldBeTrue();

        var second = await repository.SaveAsync(tenant with { DisplayName = "Andere" }, 1, CancellationToken.None);

        second.Error!.Kind.ShouldBe(ErrorKind.Conflict);
        second.Error.Arguments.ShouldBe(["tenants/MUSTER/tenant.json", 1L, 2L]);
        (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value.DisplayName.ShouldBe(tenant.DisplayName);
    }

    [Fact]
    public async Task NewTenantIsCreatedWithExpectedRevisionZero()
    {
        var repository = Repository();
        var id = TenantId.TryCreate("NEU").Value;

        (await repository.SaveAsync(new Tenant(id) { DisplayName = "Neu" }, 0, CancellationToken.None)).Value.ShouldBe(1);
        (await repository.SaveAsync(new Tenant(id), 0, CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.Conflict);
        (await repository.ListAsync(CancellationToken.None)).Value.Select(i => i.Value).ShouldBe(["MUSTER", "NEU"]);
    }

    [Fact]
    public async Task SaveWaitsForLockAndGivesUp()
    {
        var path = Path.Combine(_folder.Path, "tenants", "MUSTER", "tenant.json.lock");
        using (new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            var result = await Repository().SaveAsync(new Tenant(Muster), 1, CancellationToken.None);

            result.Error!.Kind.ShouldBe(ErrorKind.Locked);
            result.Error.MessageKey.ShouldBe(StorageMessageKeys.Locked);
        }
    }

    [Fact]
    public async Task ListIgnoresUnsafeFolderNamesAndFoldersWithoutFile()
    {
        Directory.CreateDirectory(Path.Combine(_folder.Path, "tenants", "LEER"));
        _folder.Write("tenants/ab c/tenant.json", "{}");

        (await Repository().ListAsync(CancellationToken.None)).Value.Select(i => i.Value).ShouldBe(["MUSTER"]);
    }

    [Fact]
    public async Task ListIsEmptyWithoutTenantsFolder()
    {
        using var empty = new TempFolder();

        (await Stores.Tenants(empty).ListAsync(CancellationToken.None)).Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task MissingTenantIsNotFound()
    {
        var result = await Repository().LoadAsync(TenantId.TryCreate("FEHLT").Value, CancellationToken.None);

        result.Error!.Kind.ShouldBe(ErrorKind.NotFound);
    }

    public static TheoryData<string, ErrorKind> MalformedFiles => new()
    {
        { """{"schemaVersion":1,"id":"MUSTER","unknown":1}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER" /* comment */}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER",}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","preference":{"defaultMode":3}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","preference":{"defaultMode":"Sometimes"}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","presentation":{"cutoffTime":"11.30"}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","presentation":{"closureDays":["24.12.2027"]}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"ANDERER"}""", ErrorKind.Invalid },
        { """{"id":"MUSTER"}""", ErrorKind.Invalid },
        { """{"schemaVersion":"1","id":"MUSTER"}""", ErrorKind.Invalid },
        { """{"schemaVersion":2,"id":"MUSTER"}""", ErrorKind.Unsupported },
        { """{"schemaVersion":0,"id":"MUSTER"}""", ErrorKind.Unsupported },
        { "[1,2]", ErrorKind.Invalid },
        { "not json", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","id":"MUSTER"}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","customsSoftware":{"eori":"DE0000000","eori":"DE1111111"}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","goodsLocations":[null]}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","destinationCountries":[null]}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","layouts":[null]}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","preference":{"statements":{"ApprovedExporter.de":null}}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","rules":{"specialUnitHsPrefixes":[null]}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","destinationCountries":[{"country":"CH","preference":{"language":"de"}}]}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","preference":{"defaultMode":"approvedexporter"}}""", ErrorKind.Invalid },
        { """{"schemaVersion":1,"id":"MUSTER","preference":{"defaultMode":"ApprovedExporter, RegisteredExporter"}}""", ErrorKind.Invalid },
    };

    [Fact]
    public async Task DuplicateKeyBlocksSavingInsteadOfFailing()
    {
        _folder.Write("tenants/MUSTER/tenant.json", """{"schemaVersion":1,"revision":1,"revision":2,"id":"MUSTER"}""");

        (await Repository().SaveAsync(new Tenant(Muster), 1, CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Fact]
    public async Task InvalidJsonReportsTheLineAndKeepsTechnicalDetailsOutOfTheMessage()
    {
        _folder.Write("tenants/MUSTER/tenant.json", "{\n\"schemaVersion\":1,\n\"id\":\"MUSTER\",,\n}");

        var error = (await Repository().LoadAsync(Muster, CancellationToken.None)).Error!;

        error.MessageKey.ShouldBe("Storage_InvalidContentAtLine");
        error.Arguments.ShouldBe(["tenants/MUSTER/tenant.json", 3L]);
        error.Detail.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task LoadKeepsTheIdCasingStoredInTheFile()
    {
        _folder.Write("tenants/MUSTER/tenant.json", """{"schemaVersion":1,"id":"MUSTER"}""");

        var stored = (await Repository().LoadAsync(TenantId.TryCreate("muster").Value, CancellationToken.None)).Value;

        stored.Value.Id.Value.ShouldBe("MUSTER");
    }

    [Fact]
    public async Task LogoNameWithNullCharacterIsReportedAsMissing()
    {
        _folder.Write("tenants/MUSTER/tenant.json", """{"schemaVersion":1,"id":"MUSTER","logo":"a\u0000b.png"}""");

        var stored = (await Repository().LoadAsync(Muster, CancellationToken.None)).Value;

        stored.StorageIssues.ShouldHaveSingleItem().Code.ShouldBe("TEN035");
    }

    [Theory]
    [MemberData(nameof(MalformedFiles))]
    public async Task MalformedFileIsAnError(string content, ErrorKind expected)
    {
        _folder.Write("tenants/MUSTER/tenant.json", content);

        var result = await Repository().LoadAsync(Muster, CancellationToken.None);

        result.Error!.Kind.ShouldBe(expected);
    }

    [Fact]
    public async Task MinimalFileLoadsWithDefaults()
    {
        _folder.Write("tenants/MUSTER/tenant.json", """{"schemaVersion":1,"id":"muster"}""");

        var stored = (await Repository().LoadAsync(Muster, CancellationToken.None)).Value;

        stored.Revision.ShouldBe(0);
        stored.Value.Presentation.ShouldBe(new PresentationSettings() with { ClosureDays = stored.Value.Presentation.ClosureDays });
        stored.Value.Presentation.ClosureDays.ShouldBeEmpty();
        stored.Value.Storage.InvoiceFileNamePattern.ShouldBe("{InvoiceNo}_HR");
    }

    [Fact]
    public async Task OversizedFileIsRejectedBeforeParsing()
    {
        _folder.Write("tenants/MUSTER/tenant.json", new string(' ', 2000));
        var repository = new JsonTenantRepository(Stores.Options(_folder) with { MaxFileBytes = 1000 }, TimeProvider.System);

        (await repository.LoadAsync(Muster, CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.TooLarge);
    }

    [Fact]
    public async Task CorruptExistingFileBlocksSaving()
    {
        _folder.Write("tenants/MUSTER/tenant.json", "{");

        (await Repository().SaveAsync(new Tenant(Muster), 1, CancellationToken.None)).Error!.Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Theory]
    [InlineData("logo.png", false)]
    [InlineData("fehlt.png", true)]
    [InlineData("..\\global.json", true)]
    [InlineData("C:\\Windows\\win.ini", true)]
    public async Task LogoMustExistInsideTheTenantFolder(string logo, bool expectIssue)
    {
        _folder.Write("tenants/MUSTER/logo.png", "png");
        var repository = Repository();
        var tenant = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.Value;
        await repository.SaveAsync(tenant with { Logo = logo }, 1, CancellationToken.None);

        var issues = (await repository.LoadAsync(Muster, CancellationToken.None)).Value.StorageIssues;

        if (expectIssue)
        {
            issues.ShouldHaveSingleItem().Code.ShouldBe("TEN035");
        }
        else
        {
            issues.ShouldBeEmpty();
        }
    }

    private JsonTenantRepository Repository() => Stores.Tenants(_folder);
}

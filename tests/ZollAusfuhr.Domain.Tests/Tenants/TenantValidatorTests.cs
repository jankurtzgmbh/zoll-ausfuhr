using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Domain.Tests.Tenants;

public sealed class TenantValidatorTests
{
    [Fact]
    public void CompleteTenantHasNoIssues()
    {
        Validate(TenantSamples.Valid()).ShouldBeEmpty();
    }

    [Fact]
    public void EmptyTenantReportsEveryMissingArea()
    {
        var codes = Validate(new Tenant(TenantSamples.Valid().Id)).Select(i => i.Code).ToHashSet();

        codes.ShouldBeSubsetOf(AllTenantCodes());
        codes.ShouldContain("TEN001");
        codes.ShouldContain("TEN003");
        codes.ShouldContain("TEN013");
        codes.ShouldContain("TEN030");
        codes.ShouldContain("TEN036");
        codes.ShouldContain("TEN037");
    }

    public static TheoryData<string, string, Func<Tenant, Tenant>> SingleIssueCases => new()
    {
        { "TEN001", "displayName", t => t with { DisplayName = " " } },
        { "TEN002", "contact.name", t => t with { Contact = t.Contact with { Name = "TODO" } } },
        { "TEN039", "displayName", t => t with { DisplayName = "Muster\r\nMUSTER2 bereit" } },
        { "TEN039", "goodsLocations[0].street", t => t with { GoodsLocations = [t.GoodsLocations[0] with { Street = "Weg 1\u001b[2J" }] } },
        { "TEN003", "customsSoftware.companyNumber", t => t with { CustomsSoftware = t.CustomsSoftware with { CompanyNumber = "1234" } } },
        { "TEN004", "customsSoftware.partnerNumber", t => t with { CustomsSoftware = t.CustomsSoftware with { PartnerNumber = "" } } },
        { "TEN005", "customsSoftware.customerNumber", t => t with { CustomsSoftware = t.CustomsSoftware with { CustomerNumber = "" } } },
        { "TEN006", "customsSoftware.eori", t => t with { CustomsSoftware = t.CustomsSoftware with { Eori = "D" } } },
        { "TEN007", "customsSoftware.branch", t => t with { CustomsSoftware = t.CustomsSoftware with { Branch = "12345" } } },
        { "TEN008", "contact.name", t => t with { Contact = t.Contact with { Name = new string('x', 71) } } },
        { "TEN009", "contact.phone", t => t with { Contact = t.Contact with { Phone = "" } } },
        { "TEN010", "contact.email", t => t with { Contact = t.Contact with { Email = "zoll.example.com" } } },
        { "TEN011", "storage.invoices", t => t with { Storage = t.Storage with { InvoicesFolder = "" } } },
        { "TEN041", "storage.declarations", t => t with { Storage = t.Storage with { DeclarationsFolder = @"Zoll\XML" } } },
        { "TEN041", "storage.invoices", t => t with { Storage = t.Storage with { InvoicesFolder = @"D:HR" } } },
        { "TEN041", "storage.xmlArchive", t => t with { Storage = t.Storage with { XmlArchiveFolder = @"\Archiv" } } },
        { "TEN042", "storage.xmlArchive", t => t with { Storage = t.Storage with { XmlArchiveFolder = t.Storage.DeclarationsFolder.ToUpperInvariant() + "/" } } },
        { "TEN042", "storage.invoices", t => t with { Storage = t.Storage with { InvoicesFolder = t.Storage.DeclarationsFolder } } },
        { "TEN012", "storage.invoiceFileName", t => t with { Storage = t.Storage with { InvoiceFileNamePattern = "HR_{0}" } } },
        { "TEN013", "goodsLocations", t => t with { GoodsLocations = [] } },
        { "TEN014", "goodsLocations", t => t with { GoodsLocations = [TenantSamples.Location() with { IsDefault = false }] } },
        { "TEN015", "goodsLocations[0]", t => t with { GoodsLocations = [TenantSamples.Location() with { City = "" }] } },
        { "TEN016", "goodsLocations[0].exportCustomsOffice", t => t with { GoodsLocations = [TenantSamples.Location() with { ExportCustomsOffice = "DE0000" }] } },
        { "TEN017", "goodsLocations[0].holidayRegion", t => t with { GoodsLocations = [TenantSamples.Location() with { HolidayRegion = "BW" }] } },
        { "TEN040", "goodsLocations[1].name", t => t with { GoodsLocations = [TenantSamples.Location(), TenantSamples.Location() with { Name = TenantSamples.Location().Name.ToUpperInvariant() + " ", IsDefault = false }] } },
        { "TEN018", "destinationCountries[0].country", t => WithFirstDestination(t, d => d with { Country = "Schweiz" }) },
        { "TEN019", "destinationCountries[0].country", t => WithFirstDestination(t, d => d with { Country = "fr" }) },
        { "TEN020", "destinationCountries[1].country", t => t with { DestinationCountries = [t.DestinationCountries[0], t.DestinationCountries[0]] } },
        { "TEN021", "destinationCountries[0].exitCustomsOffice", t => WithFirstDestination(t, d => d with { ExitCustomsOffice = "X" }) },
        { "TEN022", "destinationCountries[0].transit[0]", t => WithFirstDestination(t, d => d with { Transit = ["Dänemark"] }) },
        { "TEN023", "destinationCountries[0].transportMode", t => WithFirstDestination(t, d => d with { TransportMode = "30" }) },
        { "TEN024", "destinationCountries[0].preference", t => WithFirstDestination(t, d => d with { Preference = new DestinationPreference(PreferenceMode.ApprovedExporter, "de") }) },
        { "TEN025", "preference.valueThresholdEur", t => t with { Preference = t.Preference with { ValueThresholdEur = null } } },
        { "TEN026", "preference.aboveThresholdMode", t => t with { Preference = t.Preference with { AboveThresholdMode = PreferenceMode.ApprovedExporter } } },
        { "TEN027", "destinationCountries[0].preference.language", t => WithFirstDestination(t, d => d with { Preference = new DestinationPreference(PreferenceMode.WithoutAuthorisation, "fr") }) },
        { "TEN028", "presentation", t => t with { Presentation = t.Presentation with { TimeWindowFrom = new TimeOnly(10, 0) } } },
        { "TEN029", "rules.freightItemPattern", t => t with { Rules = t.Rules with { FreightItemPattern = "^(FRACHT" } } },
        { "TEN030", "rules.packagesTextRepacked", t => t with { Rules = t.Rules with { PackagesTextRepacked = "umverpackt" } } },
        { "TEN031", "rules.defaultFederalStateOfOrigin", t => t with { Rules = t.Rules with { DefaultFederalStateOfOrigin = "17" } } },
        { "TEN032", "rules.incotermFallback", t => t with { Rules = t.Rules with { IncotermFallback = "" } } },
        { "TEN033", "rules.loadCarrierWeightKg", t => t with { Rules = t.Rules with { LoadCarrierWeightKg = -1m } } },
        { "TEN034", "rules.specialUnitHsPrefixes[0]", t => t with { Rules = t.Rules with { SpecialUnitHsPrefixes = ["66A"] } } },
        { "TEN036", "markerTexts", t => t with { MarkerTexts = [] } },
        { "TEN037", "layouts", t => t with { Layouts = [] } },
        { "TEN038", "goodsLocations[0].exportCustomsOffice", t => t with { GoodsLocations = [TenantSamples.Location() with { ExportCustomsOffice = "DE111111" }] } },
        { "TEN043", "letterheads[0]", t => t with { Letterheads = ["Muster Möbel GmbH"] } },
    };

    [Theory]
    [MemberData(nameof(SingleIssueCases))]
    public void SingleDefectProducesExactlyItsIssue(string code, string field, Func<Tenant, Tenant> defect)
    {
        var issue = Validate(defect(TenantSamples.Valid())).ShouldHaveSingleItem();

        issue.Code.ShouldBe(code);
        issue.Field.ShouldBe(field);
    }

    [Theory]
    [InlineData(@"C:\Zoll\XML")]
    [InlineData("z:/Zoll/XML")]
    [InlineData(@"\\server\zoll\%TENANT%\XML")]
    [InlineData(@"%documents%\Zoll")]
    public void AFullPathIsAccepted(string folder)
    {
        var tenant = TenantSamples.Valid();

        Validate(tenant with { Storage = tenant.Storage with { DeclarationsFolder = folder } }).ShouldBeEmpty();
    }

    // With a folder of its own for the copies only the corrected invoice lies in the import folder, and the customs software takes no PDF.
    [Fact]
    public void TheInvoicesMayLieInTheImportFolderIfTheCopiesDoNot()
    {
        var tenant = TenantSamples.Valid();

        Validate(tenant with { Storage = tenant.Storage with { InvoicesFolder = tenant.Storage.DeclarationsFolder, XmlArchiveFolder = @"D:\Archiv" } }).ShouldBeEmpty();
    }

    [Fact]
    public void ALetterheadIsEnoughToCheckTheTenantOfAnInvoice()
    {
        Validate(TenantSamples.Valid() with { MarkerTexts = [], Letterheads = ["0123456789abcdef Rechnung.pdf", "FEDCBA9876543210"] }).ShouldBeEmpty();
    }

    [Fact]
    public void RegisteredExporterAboveTheLimitNeedsItsTextInTheLanguageOfTheDestination()
    {
        var tenant = TenantSamples.Valid();
        var swiss = tenant.DestinationCountries[0];
        var rex = tenant with
        {
            DestinationCountries = [swiss with { Preference = swiss.Preference! with { AboveThresholdMode = PreferenceMode.RegisteredExporter } }, tenant.DestinationCountries[1]],
        };

        var missing = Validate(rex).ShouldHaveSingleItem();
        missing.Code.ShouldBe("TEN024");
        missing.Field.ShouldBe("destinationCountries[0].preference");

        Validate(rex with
        {
            Preference = rex.Preference with
            {
                Statements = new Dictionary<string, string>(rex.Preference.Statements) { ["RegisteredExporter.de"] = "Der Ausführer (REX) erklärt ..." },
            },
        }).ShouldBeEmpty();
    }

    [Fact]
    public void AnAuthorisedStatementAboveTheLimitOfADestinationIsInvalid()
    {
        var tenant = TenantSamples.Valid();
        var swiss = tenant.DestinationCountries[0];
        var invalid = tenant with
        {
            DestinationCountries = [swiss with { Preference = swiss.Preference! with { AboveThresholdMode = PreferenceMode.ApprovedExporter } }, tenant.DestinationCountries[1]],
        };

        var issue = Validate(invalid).ShouldHaveSingleItem();
        issue.Code.ShouldBe("TEN026");
        issue.Field.ShouldBe("destinationCountries[0].preference.aboveThresholdMode");
    }

    [Fact]
    public void PlaceholderSuppressesTheFormatCheckOfTheSameField()
    {
        var tenant = TenantSamples.Valid() with
        {
            CustomsSoftware = TenantSamples.Valid().CustomsSoftware with { Eori = "TODO", CompanyNumber = "TODO" },
        };

        Validate(tenant).Select(i => i.Code).ShouldBe(["TEN002", "TEN002"]);
    }

    [Fact]
    public void PlaceholderInStatementTextIsReported()
    {
        var tenant = TenantSamples.Valid() with
        {
            Preference = TenantSamples.Valid().Preference with
            {
                Statements = new Dictionary<string, string>
                {
                    ["WithoutAuthorisation.de"] = "TODO - Wortlaut bestätigen",
                    ["WithoutAuthorisation.en"] = "The exporter declares ...",
                },
            },
        };

        var issue = Validate(tenant).ShouldHaveSingleItem();
        issue.Code.ShouldBe("TEN002");
        issue.Field.ShouldBe("preference.statements[WithoutAuthorisation.de]");
    }

    [Fact]
    public void ModesWithoutStatementNeedNoText()
    {
        var tenant = TenantSamples.Valid() with
        {
            DestinationCountries = [],
            Preference = new PreferenceSettings { DefaultMode = PreferenceMode.MovementCertificate },
        };

        Validate(tenant).ShouldBeEmpty();
    }

    [Fact]
    public void EmptyFreightPatternIsAllowedAndCatalogueIsOptional()
    {
        var tenant = TenantSamples.Valid() with { Rules = TenantSamples.Valid().Rules with { FreightItemPattern = "" } };

        TenantValidator.Validate(tenant, new GlobalSettings { EuMemberStates = ["DE"] }).ShouldBeEmpty();
    }

    [Fact]
    public void AllTenantIssueDefinitionsHaveUniqueCodesAndKeys()
    {
        var definitions = IssueCatalog.Definitions().ToList();

        definitions.Select(d => d.Code).ShouldBeUnique();
        definitions.Select(d => d.MessageKey).ShouldBeUnique();
        definitions.ShouldAllBe(d => d.MessageKey.StartsWith("Validation_", StringComparison.Ordinal));
    }

    private static Tenant WithFirstDestination(Tenant tenant, Func<DestinationCountry, DestinationCountry> change) =>
        tenant with { DestinationCountries = [change(tenant.DestinationCountries[0]), .. tenant.DestinationCountries.Skip(1)] };

    private static IReadOnlyList<ValidationIssue> Validate(Tenant tenant) =>
        TenantValidator.Validate(tenant, TenantSamples.Global());

    private static HashSet<string> AllTenantCodes() =>
        IssueCatalog.Definitions().Select(d => d.Code).Where(c => c.StartsWith("TEN", StringComparison.Ordinal)).ToHashSet();
}

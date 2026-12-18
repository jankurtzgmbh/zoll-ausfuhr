using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tests.Tenants;

/// <summary>Fictitious, complete tenant and global settings used as baseline in tests.</summary>
internal static class TenantSamples
{
    public static GlobalSettings Global() => new()
    {
        EuMemberStates = ["AT", "DE", "DK", "FR", "SE"],
        CountryNames = new Dictionary<string, string> { ["Schweiz"] = "CH", ["Österreich"] = "AT" },
        FederalStates = new Dictionary<string, string> { ["08"] = "Baden-Württemberg" },
        CustomsOffices = new Dictionary<string, string>
        {
            ["DE000000"] = "Musterzollamt",
            ["DE004055"] = "Weil am Rhein-Autobahn",
            ["SE060340"] = "Grenzübergang",
        },
    };

    public static Tenant Valid() => new(TenantId.TryCreate("MUSTER").Value)
    {
        DisplayName = "Muster Möbel GmbH",
        LegalName = "Muster Möbel GmbH",
        MarkerTexts = ["Muster Möbel GmbH"],
        CustomsSoftware = new CustomsSoftwareSettings
        {
            CompanyNumber = "001",
            PartnerNumber = "00000",
            CustomerNumber = "00000",
            Eori = "DE0000000",
            Branch = "0000",
        },
        Contact = new ContactSettings { Name = "Max Mustermann", Phone = "0711000000", Email = "zoll@example.com" },
        Storage = new StorageSettings { DeclarationsFolder = "%DOCUMENTS%\\XML", InvoicesFolder = "%DOCUMENTS%\\HR" },
        GoodsLocations = [Location()],
        DestinationCountries =
        [
            new DestinationCountry
            {
                Country = "CH",
                ExitCustomsOffice = "DE004055",
                TransportMode = "3",
                Preference = new DestinationPreference(PreferenceMode.WithoutAuthorisation, "de"),
            },
            new DestinationCountry
            {
                Country = "NO",
                ExitCustomsOffice = "SE060340",
                Transit = ["DK", "SE"],
                TransportMode = "3",
                Preference = new DestinationPreference(PreferenceMode.WithoutAuthorisation, "en"),
            },
        ],
        Preference = new PreferenceSettings
        {
            DefaultMode = PreferenceMode.WithoutAuthorisation,
            DefaultLanguage = "de",
            ValueThresholdEur = 6000m,
            Statements = new Dictionary<string, string>
            {
                ["WithoutAuthorisation.de"] = "Der Ausführer erklärt ...",
                ["WithoutAuthorisation.en"] = "The exporter declares ...",
            },
        },
        Layouts = ["standard-invoice-v1"],
        Rules = new TenantRules
        {
            FreightItemPattern = "^FRACHT",
            LoadCarrierWeightKg = 20m,
            PackagesText = "Colli: {0} Col.",
            PackagesTextRepacked = "Colli: umverpackt in {0} Col.",
            DefaultFederalStateOfOrigin = "08",
            IncotermFallback = "DAP",
            ValueToleranceEur = 0.05m,
            WeightTolerancePercent = 1m,
        },
    };

    public static GoodsLocation Location() => new()
    {
        Name = "Hauptlager",
        Street = "Musterstraße 1",
        PostalCode = "70000",
        City = "Musterstadt",
        ExportCustomsOffice = "DE000000",
        IsDefault = true,
        HolidayRegion = "DE-BW",
    };
}

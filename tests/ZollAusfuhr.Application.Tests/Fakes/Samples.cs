using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tests.Fakes;

internal static class Samples
{
    public static TenantId Id(string value) => TenantId.TryCreate(value).Value;

    public static GlobalSettings Global() => new() { EuMemberStates = ["DE", "FR"] };

    public static GoodsLocation Location(string region = "DE-BW") => new()
    {
        Name = "Hauptlager",
        Street = "Musterstraße 1",
        PostalCode = "70000",
        City = "Musterstadt",
        ExportCustomsOffice = "DE000000",
        IsDefault = true,
        HolidayRegion = region,
    };

    public static Tenant Tenant(string id) => new(Id(id))
    {
        DisplayName = "Muster Möbel GmbH",
        MarkerTexts = ["Muster Möbel GmbH"],
        CustomsSoftware = new CustomsSoftwareSettings
        {
            CompanyNumber = "999",
            PartnerNumber = "12345",
            CustomerNumber = "54321",
            Eori = "DE0000000",
            Branch = "0000",
        },
        Contact = new ContactSettings { Name = "Max Mustermann", Phone = "0711000000", Email = "zoll@example.com" },
        Storage = new StorageSettings { DeclarationsFolder = "%DOCUMENTS%\\XML", InvoicesFolder = "%DOCUMENTS%\\HR" },
        GoodsLocations = [Location()],
        Layouts = ["standard-invoice-v1"],
        Rules = new TenantRules
        {
            PackagesText = "Colli: {0} Col.",
            PackagesTextRepacked = "Colli: umverpackt in {0} Col.",
            DefaultFederalStateOfOrigin = "08",
            IncotermFallback = "DAP",
        },
    };
}

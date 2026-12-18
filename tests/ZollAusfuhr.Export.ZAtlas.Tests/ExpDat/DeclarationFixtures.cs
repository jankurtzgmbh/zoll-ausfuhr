using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Export.ZAtlas.Tests.ExpDat;

/// <summary>A fictitious declaration: two invoices, three items, a route over two transit countries.</summary>
internal static class DeclarationFixtures
{
    public static ExportDeclaration Sample() => new()
    {
        Declarant = new Declarant(
            TenantId.TryCreate("MUSTER").Value,
            new CustomsSoftwareSettings { CompanyNumber = "999", PartnerNumber = "11111", CustomerNumber = "22222", Eori = "DE1234567", Branch = "0000" },
            new ContactSettings { Name = "Erika Mustermann", Phone = "0123456789", Email = "export@example.invalid" }),
        Reference = "1001",
        InvoiceNumbers = ["1001", "1002"],
        DeliveryNoteReference = "DN-1, DN-2",
        Consignee = new Address
        {
            Name = "Muster AG",
            Addition = "Abt. Einkauf",
            Street = "Hauptstrasse 1",
            PostalCode = "4000",
            City = "Basel",
            Country = CountryCode.TryCreate("CH").Value,
        },
        Destination = CountryCode.TryCreate("CH").Value,
        Incoterm = Incoterm.TryCreate("DAP").Value,
        IncotermPlace = "Basel",
        GoodsLocation = new GoodsLocation { Name = "Lager", Addition = "Tor 3", Street = "Industriestrasse 5", PostalCode = "12345", City = "Beispielstadt", ExportCustomsOffice = "DE000000" },
        ExportCustomsOffice = CustomsOfficeNumber.TryCreate("DE000000").Value,
        ExitCustomsOffice = CustomsOfficeNumber.TryCreate("DE004055").Value,
        TransportMode = "3",
        Route = [new RouteStop(1, Country("DE")), new RouteStop(20, Country("AT")), new RouteStop(99, Country("CH"))],
        InvoiceValue = Money.Euro(2398m),
        GrossMass = Mass.TryCreate(207.4m).Value,
        Packages = 31,
        PresentationFrom = new DateTime(2027, 1, 5, 8, 0, 0),
        PresentationTo = new DateTime(2027, 1, 5, 10, 0, 0),
        Items =
        [
            Item(1, "94016900", "DE", "08", "Hocker, Teak <massiv> & geoelt", 287m, 16m, 207.4m, 31),
            Item(2, "94036010", "DE", "08", "Beistelltisch", 1587m, 109m, 0m, 0, specialUnit: 4),
            Item(3, "94036090", "CN", "99", "Wandregal", 524m, 26.9m, 0m, 0),
        ],
    };

    public static CountryCode Country(string code) => CountryCode.TryCreate(code).Value;

    private static DeclarationItem Item(int number, string hs, string origin, string state, string text, decimal value, decimal net, decimal gross, int packages, int? specialUnit = null) => new()
    {
        Number = number,
        HsCode = HsCode.TryCreate(hs).Value,
        Origin = Country(origin),
        FederalState = state,
        Description = text,
        Value = Money.Euro(value),
        StatisticalValue = (int)value,
        PreviousProcedure = origin == "DE" ? "00" : "40",
        NetMass = Mass.TryCreate(net).Value,
        GrossMass = Mass.TryCreate(gross).Value,
        Packages = packages,
        SpecialUnitQuantity = specialUnit,
    };
}

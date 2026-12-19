using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Tests.Fakes;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Application.Tests.Validation;

/// <summary>A complete, valid invoice and tenant; tests change one thing and expect one finding.</summary>
internal static class ValidationFixtures
{
    /// <summary>Gets the global settings; the limits of the simplified procedure are low so that it does not show up in every test.</summary>
    public static GlobalSettings Global { get; } = Samples.Global() with
    {
        Limits = new FormatLimits { SimplifiedProcedureMaxValueEur = 50m, SimplifiedProcedureMaxGrossKg = 50m },
    };

    public static Tenant Tenant(Func<Tenant, Tenant>? change = null)
    {
        var tenant = Samples.Tenant("MUSTER") with
        {
            DestinationCountries = [new DestinationCountry { Country = "CH", ExitCustomsOffice = "DE004055", TransportMode = "3" }],
            Rules = Samples.Tenant("MUSTER").Rules with { ValueToleranceEur = 1m, WeightTolerancePercent = 1m },
        };
        return change is null ? tenant : change(tenant);
    }

    /// <summary>Returns a tenant that prints a preference statement for Switzerland up to 6,000 euros.</summary>
    /// <param name="mode">The preference mode for Switzerland.</param>
    /// <returns>The tenant.</returns>
    public static Tenant WithPreference(PreferenceMode mode = PreferenceMode.WithoutAuthorisation) => Tenant(tenant => tenant with
    {
        DestinationCountries = [tenant.DestinationCountries[0] with { Preference = new DestinationPreference(mode, "de") }],
        Preference = new PreferenceSettings
        {
            ValueThresholdEur = 6000m,
            Statements = new Dictionary<string, string> { [$"{mode}.de"] = "Der Ausführer erklärt ..." },
        },
    });

    public static Address Address(string country = "CH") => new()
    {
        Name = "Muster AG",
        Street = "Weg 1",
        PostalCode = "4000",
        City = "Basel",
        Country = CountryCode.TryCreate(country).Value,
    };

    public static LineItem Item(string position = "1", decimal value = 100m) => new()
    {
        Position = position,
        ItemNumber = "A-" + position,
        Description = "Tisch",
        Quantity = Quantity.TryCreate(2m, "Stk").Value,
        Value = Money.Euro(value),
        NetMass = Mass.TryCreate(10m).Value,
        GrossMass = Mass.TryCreate(12m).Value,
        HsCode = HsCode.TryCreate("94036090").Value,
        Origin = CountryCode.TryCreate("DE").Value,
        FederalStateOfOrigin = FederalStateCode.TryCreate("08").Value,
        PreferenceMark = PreferenceMark.Preferential,
    };

    public static Invoice Invoice(string number = "1001") => new(InvoiceNumber.TryCreate(number).Value)
    {
        DeliveryNoteNumber = "DN-1",
        Importer = Address(),
        DeliveryAddress = Address(),
        Incoterm = Domain.ValueObjects.Incoterm.TryCreate("DAP").Value,
        IncotermPlace = "Basel",
        Items = [Item()],
        TotalValue = Money.Euro(100m),
        TotalNetMass = Mass.TryCreate(10m).Value,
        TotalGrossMass = Mass.TryCreate(12m).Value,
        GrossMassIncludingLoadCarriers = Mass.TryCreate(20m).Value,
        Packages = 1,
    };

    public static ExtractedInvoice Extracted(Invoice invoice, string? statement = null) =>
        new(invoice, 1) { PrintedPreferenceStatement = statement };

    public static ExtractedDocument Document(params ExtractedInvoice[] invoices) => new(invoices, []);
}

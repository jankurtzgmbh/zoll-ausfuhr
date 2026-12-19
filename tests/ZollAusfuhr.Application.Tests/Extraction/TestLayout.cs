using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Tests.Extraction;

/// <summary>A small layout profile and matching document parts for the extraction tests.</summary>
internal static class TestLayout
{
    public static LayoutProfile Profile { get; } = new(LayoutProfileId.TryCreate("test-layout").Value)
    {
        DisplayName = "Test",
        Fingerprint = ["Invoice", "Importer"],
        InvoiceStartPattern = @"^Invoice\b",
        HeaderFields =
        [
            new HeaderFieldRule(HeaderField.InvoiceNumber, @"^Invoice\s+(?<value>\d+)"),
            new HeaderFieldRule(HeaderField.DeliveryNoteNumber, @"Note:\s*(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.InvoiceDate, @"Date:\s*(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.Incoterm, @"^Terms:\s*(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.TotalValue, @"^Total:\s*(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.TotalGrossMass, @"^Gross:\s*(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.TotalNetMass, @"^Net:\s*(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.GrossMassInclLoadCarriers, @"^Pallets:\s*(?<value>\S+)"),
            new HeaderFieldRule(HeaderField.Packages, @"^Packages:\s*(?<value>\S+)"),
        ],
        DateFormat = "dd.MM.yyyy",
        AmountSeparator = DecimalSeparator.Comma,
        ItemWeightSeparator = DecimalSeparator.Point,
        DefaultCurrency = "EUR",
        Addresses = new AddressRules
        {
            HeadingPattern = "^Importer",
            DeliveryColumnText = "Delivery",
            CountryLinePattern = @"^(?<country>[A-Z]{2})-(?<postalCode>\S+)\s+(?<city>\S.*)$",
            MaxLines = 5,
        },
        ItemTable = new ItemTableRules
        {
            StartPattern = "^Pos Item",
            EndPattern = "^(?:Terms|Total)",
            RowPattern = @"^(?<position>\d+)\s+(?<itemNumber>\S+)\s+(?<description>\S.*?)\s+(?:(?<unitPrice>[\d.,]+)\s+each\s+)?(?<quantity>-?[\d.,]+)\s*(?<unit>pcs)\s+(?<total>-?[\d.,]+)(?:\s*(?<currency>[A-Z]{3}|€))?(?:\s+(?<hsCode>\d+))?$",
            RowStartMaxLeft = 60,
            WeightPattern = @"^(?<description>.*?)\s*(?<net>[\d.,]+)\s*kg\s+(?<gross>[\d.,]+)\s*kg$",
            OriginMinLeft = 400,
            PreferentialMark = "EU",
            NonPreferentialMark = "NU",
            ContinuationMinIndent = 30,
        },
        Statement = new StatementRules { StartPattern = "^The exporter", MaxLines = 3 },
        IgnorePatterns = [@"^Page \d+$"],
    };

    public static ExtractionSettings Settings { get; } = new(new GlobalSettings
    {
        CountryNames = new Dictionary<string, string> { ["Deutschland"] = "DE", ["Österreich"] = "AT", ["China"] = "CN" },
        FederalStates = new Dictionary<string, string> { ["06"] = "Hessen", ["08"] = "Baden-Württemberg" },
    })
    {
        FreightItemPattern = "^FREIGHT",
    };

    /// <summary>Adds the invoice title, numbers, date and both addresses.</summary>
    public static TextBuilder Header(this TextBuilder text, string number = "1001") => text
        .Add(40, 50, $"Invoice {number}")
        .Add(40, 62, "Note: DN-7")
        .Add(300, 62, "Date: 05.02.2027")
        .Add(40, 80, "Importer")
        .Add(300, 80, "Delivery address")
        .Add(40, 92, "Sample Trading Ltd")
        .Add(40, 104, "1 Example Road")
        .Add(40, 116, "CH-8000 Zürich")
        .Add(40, 140, "Pos Item Description Quantity Total Code");

    /// <summary>Adds an item row with two weight lines, origin and mark; takes 60 points.</summary>
    public static TextBuilder Item(this TextBuilder text, double top, string position, string origin = "Deutschland (Hessen)") => text
        .Add(40, top, $"{position} A-{position} Oak shelf")
        .Add(250, top, "2 pcs 1.234,50 EUR 94036090")
        .Add(100, top + 12, "oiled")
        .Add(250, top + 12, "1.50 kg 2.00 kg")
        .Add(250, top + 24, "3.00 kg 4.00 kg")
        .Add(420, top + 36, origin)
        .Add(480, top + 48, "EU");

    /// <summary>Adds the totals below the table.</summary>
    public static TextBuilder Totals(this TextBuilder text, double top) => text
        .Add(40, top, "Terms: DAP")
        .Add(40, top + 12, "Total: 1.234,50")
        .Add(40, top + 24, "Gross: 4,00")
        .Add(300, top + 24, "The exporter declares")
        .Add(40, top + 36, "Net: 3,00")
        .Add(300, top + 36, "preferential origin.")
        .Add(40, top + 48, "Pallets: 24,00")
        .Add(40, top + 60, "Packages: 2")
        .Add(300, top + 60, "Sample City, 05.02.2027");
}

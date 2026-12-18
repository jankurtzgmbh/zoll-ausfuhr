namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>
/// The synthetic sample documents. All companies, persons, items and numbers are fictitious;
/// together the documents cover the edge cases listed in the specification (test data).
/// </summary>
public static class SampleCatalog
{
    private const string StatementGerman =
        "Der Ausführer der Waren, auf die sich dieses Handelspapier bezieht, erklärt, dass diese Waren, "
        + "soweit nicht anders angegeben, präferenzbegünstigte EU Ursprungswaren sind.";

    private const string StatementEnglish =
        "The exporter of the products covered by this document declares that, except where otherwise "
        + "clearly indicated, these products are of EU preferential origin.";

    private static readonly string[] Norway = ["Nordlys Interiør AS", "Eksempelveien 1", "NO-0001 Oslo"];
    private static readonly string[] Switzerland = ["Beispiel Wohnen AG", "Musterweg 5", "CH-8000 Zürich"];
    private static readonly string[] Japan = ["Sakura Living K.K.", "1-2-3 Mihon", "JP-100-0001 Tokyo"];
    private static readonly string[] Austria = ["Muster Einrichtung GmbH", "Beispielgasse 2", "AT-1010 Wien"];

    public static IReadOnlyList<SampleDocument> Documents { get; } =
    [
        Standard(),
        Consolidated(),
        FreightItem(),
        LongItemNumber(),
        NonEuOrigin(),
        UnknownDestination(),
        EuDestination(),
        ManyItems(),
    ];

    private static SampleDocument Standard() => new()
    {
        Name = "standard-single-invoice",
        Purpose = "One invoice, all totals, packages and gross mass incl. load carriers printed",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900101-11012027",
                DeliveryNote = "LIA900101",
                Date = new DateOnly(2027, 1, 11),
                Importer = Norway,
                Lines =
                [
                    SampleItems.WallShelfLarge("1", 12),
                    SampleItems.WallShelfSmall("2", 5),
                    SampleItems.SideTable("3", 3),
                ],
            },
        ],
        GrossInclLoadCarriers = 103.40m,
        PackagesLine = "Colli: 3 Col.",
        Statement = StatementEnglish,
        PlaceAndDate = "Musterstadt, 11.01.2027",
    };

    private static SampleDocument Consolidated() => new()
    {
        Name = "consolidated-two-invoices",
        Purpose = "Two invoices in one PDF, EU/NU preference marks, weight totals of zero, blank load carrier line",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900201-12012027",
                DeliveryNote = "LIA900201",
                Date = new DateOnly(2027, 1, 12),
                Importer = Norway,
                Lines =
                [
                    SampleItems.WallShelfLarge("1", 12),
                    SampleItems.WallShelfSmall("2", 5),
                    SampleItems.SideTable("3", 3),
                    SampleItems.StepStool("4", 10),
                ],
            },
            new SampleInvoice
            {
                Number = "900202-12012027",
                DeliveryNote = "LIA900202",
                Date = new DateOnly(2027, 1, 12),
                Importer = Norway,
                Lines = [SampleItems.TeakStool("1", 2)],
            },
        ],
        ZeroWeightTotals = true,
        Statement = StatementEnglish,
        PlaceAndDate = "Musterstadt, 13.01.2027",
    };

    private static SampleDocument FreightItem() => new()
    {
        Name = "freight-item",
        Purpose = "Freight row that is not a customs item but counts towards the invoice value",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900301-13012027",
                DeliveryNote = "LIA900301",
                Date = new DateOnly(2027, 1, 13),
                Importer = Switzerland,
                DeliveryAddress = ["Beispiel Wohnen AG, Lager", "Probestrasse 12", "CH-4000 Basel"],
                Lines =
                [
                    SampleItems.SideTable("1", 4),
                    SampleItems.StepStool("2", 6),
                    SampleItems.Freight("3", 85.00m),
                ],
            },
        ],
        GrossInclLoadCarriers = 129.60m,
        PackagesLine = "Colli: umverpackt in 2 Col.",
        Statement = StatementGerman,
        PlaceAndDate = "Musterstadt, 13.01.2027",
    };

    private static SampleDocument LongItemNumber() => new()
    {
        Name = "long-item-number",
        Purpose = "Item number so long that it runs into the description column",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900401-14012027",
                DeliveryNote = "LIA900401",
                Date = new DateOnly(2027, 1, 14),
                Importer = Switzerland,
                Lines =
                [
                    SampleItems.WallShelfLarge("1", 2) with { ItemNumber = "100101-000123-XL" },
                    SampleItems.WallShelfSmall("2", 8),
                ],
            },
        ],
        Statement = StatementGerman,
        PlaceAndDate = "Musterstadt, 14.01.2027",
    };

    private static SampleDocument NonEuOrigin() => new()
    {
        Name = "non-eu-origin",
        Purpose = "Non-EU origin marked NU, and non-EU origin wrongly marked EU",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900501-15012027",
                DeliveryNote = "LIA900501",
                Date = new DateOnly(2027, 1, 15),
                Importer = Switzerland,
                Lines =
                [
                    SampleItems.WallShelfLarge("1", 6),
                    SampleItems.Lamp("2", 4),
                    SampleItems.TeakStool("3", 2) with { PreferenceMark = "EU" },
                ],
            },
        ],
        Statement = StatementGerman,
        PlaceAndDate = "Musterstadt, 15.01.2027",
    };

    private static SampleDocument UnknownDestination() => new()
    {
        Name = "unknown-destination",
        Purpose = "Destination country that the sample tenant does not know; no preference statement",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900601-18012027",
                DeliveryNote = "LIA900601",
                Date = new DateOnly(2027, 1, 18),
                Importer = Japan,
                Lines = [SampleItems.SideTable("1", 2), SampleItems.StepStool("2", 2)],
            },
        ],
        Incoterm = "FCA",
    };

    private static SampleDocument EuDestination() => new()
    {
        Name = "eu-destination",
        Purpose = "Destination inside the EU, which needs no export declaration",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900701-19012027",
                DeliveryNote = "LIA900701",
                Date = new DateOnly(2027, 1, 19),
                Importer = Austria,
                Lines = [SampleItems.WallShelfSmall("1", 10)],
            },
        ],
    };

    private static SampleDocument ManyItems() => new()
    {
        Name = "many-items",
        Purpose = "Item table that continues on further pages",
        Invoices =
        [
            new SampleInvoice
            {
                Number = "900801-20012027",
                DeliveryNote = "LIA900801",
                Date = new DateOnly(2027, 1, 20),
                Importer = Norway,
                Lines =
                [
                    SampleItems.WallShelfLarge("1", 1),
                    SampleItems.WallShelfSmall("2", 2),
                    SampleItems.SideTable("3", 3),
                    SampleItems.StepStool("4", 4),
                    SampleItems.TeakStool("5", 5),
                    SampleItems.Lamp("6", 6),
                    SampleItems.WallShelfLarge("7", 7),
                    SampleItems.WallShelfSmall("8", 8),
                    SampleItems.SideTable("9", 9),
                    SampleItems.StepStool("10", 10),
                    SampleItems.TeakStool("11", 11),
                    SampleItems.Lamp("12", 12),
                    SampleItems.WallShelfLarge("13", 13),
                    SampleItems.WallShelfSmall("14", 14),
                ],
            },
        ],
        GrossInclLoadCarriers = 1250.00m,
        PackagesLine = "Colli: 9 Col.",
        Statement = StatementEnglish,
        PlaceAndDate = "Musterstadt, 20.01.2027",
    };
}

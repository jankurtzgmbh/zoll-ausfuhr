namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>Fictitious items used by the sample documents.</summary>
internal static class SampleItems
{
    public static SampleLine WallShelfLarge(string position, decimal quantity) => new()
    {
        Position = position,
        ItemNumber = "100101",
        Description = "Wandregal MUSTER, 60 x 9 x 16 cm",
        DescriptionContinued = "Eiche massiv, geölt",
        UnitPrice = 32.00m,
        Quantity = quantity,
        HsCode = "94036090",
        NetPerUnit = 1.70m,
        GrossPerUnit = 2.20m,
        Origin = "Deutschland (Hessen)",
        PreferenceMark = "EU",
    };

    public static SampleLine WallShelfSmall(string position, decimal quantity) => new()
    {
        Position = position,
        ItemNumber = "100102",
        Description = "Wandregal MUSTER, 40 x 9 x 16 cm",
        DescriptionContinued = "Eiche massiv, geölt",
        UnitPrice = 28.00m,
        Quantity = quantity,
        HsCode = "94036090",
        NetPerUnit = 1.30m,
        GrossPerUnit = 1.80m,
        Origin = "Deutschland (Baden-Württemberg)",
        PreferenceMark = "EU",
    };

    public static SampleLine SideTable(string position, decimal quantity) => new()
    {
        Position = position,
        ItemNumber = "200201",
        Description = "Beistelltisch BEISPIEL, Eiche massiv",
        DescriptionContinued = "geölt 42 x 42 x 42 cm",
        UnitPrice = 131.60m,
        Quantity = quantity,
        HsCode = "94036010",
        NetPerUnit = 15.00m,
        GrossPerUnit = 16.00m,
        Origin = "Slowenien",
        PreferenceMark = "EU",
    };

    public static SampleLine StepStool(string position, decimal quantity) => new()
    {
        Position = position,
        ItemNumber = "200305",
        Description = "Tritthocker PROBE, Eiche natur geölt,",
        DescriptionContinued = "40 x 45 x 40 cm, zwei Stufen",
        UnitPrice = 119.20m,
        Quantity = quantity,
        HsCode = "94036010",
        NetPerUnit = 6.40m,
        GrossPerUnit = 7.60m,
        Origin = "Slowenien",
        PreferenceMark = "EU",
    };

    public static SampleLine TeakStool(string position, decimal quantity) => new()
    {
        Position = position,
        ItemNumber = "300410",
        Description = "Hocker TESTA, Teak massiv,",
        DescriptionContinued = "50 x 40 x 45 cm",
        UnitPrice = 143.60m,
        Quantity = quantity,
        HsCode = "94016900",
        NetPerUnit = 8.00m,
        GrossPerUnit = 9.00m,
        Origin = "Indonesien",
        PreferenceMark = "NU",
    };

    public static SampleLine Lamp(string position, decimal quantity) => new()
    {
        Position = position,
        ItemNumber = "300522",
        Description = "Tischleuchte EXEMPEL, Metall schwarz",
        DescriptionContinued = "Höhe 45 cm",
        UnitPrice = 89.90m,
        Quantity = quantity,
        HsCode = "94052100",
        NetPerUnit = 2.10m,
        GrossPerUnit = 2.80m,
        Origin = "China",
        PreferenceMark = "NU",
    };

    public static SampleLine Freight(string position, decimal amount) => new()
    {
        Position = position,
        ItemNumber = "FRACHT",
        Description = "Frachtkosten",
        UnitPrice = amount,
        Quantity = 1,
        IsFreight = true,
    };
}

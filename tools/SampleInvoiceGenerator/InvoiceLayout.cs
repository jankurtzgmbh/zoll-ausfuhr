namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>Positions of the synthetic invoice layout in points (A4, origin at the upper left corner).</summary>
internal static class InvoiceLayout
{
    public const double PageWidth = 595;
    public const double PageHeight = 842;

    public const double TextSize = 9;
    public const double TitleSize = 13;
    public const double LineHeight = 11;

    public const double Left = 40;
    public const double Right = 560;
    public const double ItemNumberX = 70;
    public const double DescriptionX = 125;
    public const double PriceX = 300;
    public const double QuantityX = 385;
    public const double TotalX = 430;
    public const double DeliveryAddressX = 265;
    public const double DateX = 430;
    public const double StatementX = 300;

    public const double FirstRowTop = 250;
    public const double ContinuedRowTop = 70;
    public const double LastRowBottom = 770;
    public const double LegendTop = 805;

    /// <summary>Height of one item row including the gap to the next row.</summary>
    public const double ItemRowHeight = 7 * LineHeight;

    public const double FreightRowHeight = 2 * LineHeight;

    public const int StatementLineLength = 54;
}

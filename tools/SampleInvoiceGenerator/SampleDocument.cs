namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>A synthetic PDF document: one or more invoices followed by one totals block.</summary>
public sealed record SampleDocument
{
    /// <summary>File name without extension.</summary>
    public required string Name { get; init; }

    /// <summary>Edge case covered by this document, for the sample index.</summary>
    public required string Purpose { get; init; }

    public required IReadOnlyList<SampleInvoice> Invoices { get; init; }

    public string Incoterm { get; init; } = "DAP";

    /// <summary>ISO code printed behind every amount.</summary>
    public string Currency { get; init; } = "EUR";

    /// <summary>Prints the weight totals as 0,00 kg although the items carry weights.</summary>
    public bool ZeroWeightTotals { get; init; }

    /// <summary>Gross mass including load carriers; an underscore blank is printed when missing.</summary>
    public decimal? GrossInclLoadCarriers { get; init; }

    /// <summary>Complete packages line, for example "Colli: 4 Col."; omitted when empty.</summary>
    public string PackagesLine { get; init; } = string.Empty;

    /// <summary>Preference statement; omitted when empty.</summary>
    public string Statement { get; init; } = string.Empty;

    public string PlaceAndDate { get; init; } = string.Empty;

    public IEnumerable<SampleLine> AllLines => Invoices.SelectMany(invoice => invoice.Lines);

    public decimal TotalValue => AllLines.Sum(line => line.Total);

    public decimal TotalNet => AllLines.Sum(line => line.NetTotal);

    public decimal TotalGross => AllLines.Sum(line => line.GrossTotal);
}

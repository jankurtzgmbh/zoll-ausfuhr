namespace ZollAusfuhr.Domain.Configuration;

/// <summary>Length and count limits of the target format and simplified-procedure thresholds.</summary>
public sealed record FormatLimits
{
    /// <summary>Gets the maximum length of an invoice number as reference number.</summary>
    public int InvoiceNumberMaxLength { get; init; } = 22;

    /// <summary>Gets the maximum length of a goods description of a declaration item.</summary>
    public int DescriptionMaxLength { get; init; } = 280;

    /// <summary>Gets the maximum number of items of one declaration.</summary>
    public int MaxDeclarationItems { get; init; } = 999;

    /// <summary>Gets the value up to which the simplified procedure may be possible (information only).</summary>
    public decimal SimplifiedProcedureMaxValueEur { get; init; } = 1000m;

    /// <summary>Gets the gross mass up to which the simplified procedure may be possible (information only).</summary>
    public decimal SimplifiedProcedureMaxGrossKg { get; init; } = 1000m;
}

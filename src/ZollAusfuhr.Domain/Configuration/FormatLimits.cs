namespace ZollAusfuhr.Domain.Configuration;

/// <summary>Length and count limits of the target format and simplified-procedure thresholds.</summary>
public sealed record FormatLimits
{
    /// <summary>Gets the maximum length of an invoice number as reference number.</summary>
    public int InvoiceNumberMaxLength { get; init; } = 22;

    /// <summary>Gets the maximum length of a goods description of a declaration item.</summary>
    public int DescriptionMaxLength { get; init; } = 280;

    /// <summary>The most items one declaration of the target format can carry (item numbers have three digits).</summary>
    public const int FormatMaxDeclarationItems = 999;

    /// <summary>Gets the maximum number of items of one declaration; at most <see cref="FormatMaxDeclarationItems"/>.</summary>
    public int MaxDeclarationItems { get; init; } = FormatMaxDeclarationItems;

    /// <summary>Gets the maximum number of digits of the company number in the customs software.</summary>
    public int CompanyNumberMaxDigits { get; init; } = 3;

    /// <summary>Gets the maximum number of digits of the branch number in the customs software.</summary>
    public int BranchMaxDigits { get; init; } = 4;

    /// <summary>Gets the maximum length of the contact person's name.</summary>
    public int ContactNameMaxLength { get; init; } = 70;

    /// <summary>Gets the maximum length of the contact person's phone number.</summary>
    public int ContactPhoneMaxLength { get; init; } = 35;

    /// <summary>Gets the maximum length of the contact person's email address.</summary>
    public int ContactEmailMaxLength { get; init; } = 256;

    /// <summary>Gets the value up to which the simplified procedure may be possible (information only).</summary>
    public decimal SimplifiedProcedureMaxValueEur { get; init; } = 1000m;

    /// <summary>Gets the gross mass up to which the simplified procedure may be possible (information only).</summary>
    public decimal SimplifiedProcedureMaxGrossKg { get; init; } = 1000m;
}

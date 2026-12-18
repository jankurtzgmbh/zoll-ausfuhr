namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record LimitsDto
{
    public int? InvoiceNumberMaxLength { get; init; }

    public int? DescriptionMaxLength { get; init; }

    public int? MaxDeclarationItems { get; init; }

    public int? CompanyNumberMaxDigits { get; init; }

    public int? BranchMaxDigits { get; init; }

    public int? ContactNameMaxLength { get; init; }

    public int? ContactPhoneMaxLength { get; init; }

    public int? ContactEmailMaxLength { get; init; }

    public decimal? SimplifiedProcedureMaxValueEur { get; init; }

    public decimal? SimplifiedProcedureMaxGrossKg { get; init; }
}

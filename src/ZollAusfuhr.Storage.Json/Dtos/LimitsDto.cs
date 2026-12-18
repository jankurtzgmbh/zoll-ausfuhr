namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record LimitsDto
{
    public int? InvoiceNumberMaxLength { get; init; }

    public int? DescriptionMaxLength { get; init; }

    public int? MaxDeclarationItems { get; init; }

    public decimal? SimplifiedProcedureMaxValueEur { get; init; }

    public decimal? SimplifiedProcedureMaxGrossKg { get; init; }
}

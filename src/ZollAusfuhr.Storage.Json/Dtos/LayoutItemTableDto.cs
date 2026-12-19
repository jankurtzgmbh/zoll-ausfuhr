namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record LayoutItemTableDto
{
    public string? StartPattern { get; init; }

    public string? EndPattern { get; init; }

    public string? RowPattern { get; init; }

    public double? RowStartMaxLeft { get; init; }

    public string? WeightPattern { get; init; }

    public string? SetHeaderPattern { get; init; }

    public double? OriginMinLeft { get; init; }

    public string? PreferentialMark { get; init; }

    public string? NonPreferentialMark { get; init; }

    public double? ContinuationMinIndent { get; init; }
}

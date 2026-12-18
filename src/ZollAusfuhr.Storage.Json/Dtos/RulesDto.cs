using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Storage.Json.Dtos;

internal sealed record RulesDto
{
    public string? FreightItemPattern { get; init; }

    public decimal? LoadCarrierWeightKg { get; init; }

    public string? PackagesText { get; init; }

    public string? PackagesTextRepacked { get; init; }

    public List<string>? SpecialUnitHsPrefixes { get; init; }

    public string? DefaultFederalStateOfOrigin { get; init; }

    public string? IncotermFallback { get; init; }

    public ConsigneeSource? DefaultConsignee { get; init; }

    public ShipmentDeclarationMode? ShipmentDeclaration { get; init; }

    public decimal? ValueToleranceEur { get; init; }

    public decimal? WeightTolerancePercent { get; init; }
}

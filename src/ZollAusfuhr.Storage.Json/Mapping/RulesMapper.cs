using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Storage.Json.Dtos;

namespace ZollAusfuhr.Storage.Json.Mapping;

internal static class RulesMapper
{
    public static TenantRules ToDomain(RulesDto dto)
    {
        var defaults = new TenantRules();
        return new TenantRules
        {
            FreightItemPattern = dto.FreightItemPattern ?? string.Empty,
            LoadCarrierWeightKg = dto.LoadCarrierWeightKg ?? defaults.LoadCarrierWeightKg,
            PackagesText = dto.PackagesText ?? string.Empty,
            PackagesTextRepacked = dto.PackagesTextRepacked ?? string.Empty,
            SpecialUnitHsPrefixes = [.. dto.SpecialUnitHsPrefixes ?? []],
            DefaultFederalStateOfOrigin = dto.DefaultFederalStateOfOrigin ?? string.Empty,
            IncotermFallback = dto.IncotermFallback ?? string.Empty,
            DefaultConsignee = dto.DefaultConsignee ?? defaults.DefaultConsignee,
            ShipmentDeclaration = dto.ShipmentDeclaration ?? defaults.ShipmentDeclaration,
            ValueToleranceEur = dto.ValueToleranceEur ?? defaults.ValueToleranceEur,
            WeightTolerancePercent = dto.WeightTolerancePercent ?? defaults.WeightTolerancePercent,
        };
    }

    public static RulesDto ToDto(TenantRules rules) => new()
    {
        FreightItemPattern = rules.FreightItemPattern,
        LoadCarrierWeightKg = rules.LoadCarrierWeightKg,
        PackagesText = rules.PackagesText,
        PackagesTextRepacked = rules.PackagesTextRepacked,
        SpecialUnitHsPrefixes = [.. rules.SpecialUnitHsPrefixes],
        DefaultFederalStateOfOrigin = rules.DefaultFederalStateOfOrigin,
        IncotermFallback = rules.IncotermFallback,
        DefaultConsignee = rules.DefaultConsignee,
        ShipmentDeclaration = rules.ShipmentDeclaration,
        ValueToleranceEur = rules.ValueToleranceEur,
        WeightTolerancePercent = rules.WeightTolerancePercent,
    };
}

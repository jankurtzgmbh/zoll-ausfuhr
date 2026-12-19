using ZollAusfuhr.Domain.Layouts;
using ZollAusfuhr.Storage.Json.Dtos;

namespace ZollAusfuhr.Storage.Json.Mapping;

/// <summary>Converts between the layout profile file format and the domain model. Missing values become defaults.</summary>
internal static class LayoutProfileMapper
{
    public static LayoutProfile ToDomain(LayoutProfileDto dto, LayoutProfileId id)
    {
        var defaults = new LayoutProfile(id);
        return defaults with
        {
            DisplayName = dto.DisplayName ?? string.Empty,
            Fingerprint = [.. dto.Fingerprint ?? []],
            InvoiceStartPattern = dto.InvoiceStartPattern ?? string.Empty,
            HeaderFields = [.. (dto.HeaderFields ?? []).Select(ToDomain)],
            DateFormat = dto.DateFormat ?? defaults.DateFormat,
            AmountSeparator = dto.AmountSeparator ?? defaults.AmountSeparator,
            ItemWeightSeparator = dto.ItemWeightSeparator ?? defaults.ItemWeightSeparator,
            DefaultCurrency = string.IsNullOrWhiteSpace(dto.DefaultCurrency) ? null : dto.DefaultCurrency,
            Addresses = ToDomain(dto.Addresses ?? new LayoutAddressesDto()),
            ItemTable = ToDomain(dto.ItemTable ?? new LayoutItemTableDto()),
            Statement = new StatementRules
            {
                StartPattern = dto.Statement?.StartPattern ?? string.Empty,
                EndPattern = dto.Statement?.EndPattern ?? string.Empty,
                MaxLines = dto.Statement?.MaxLines ?? new StatementRules().MaxLines,
            },
            IgnorePatterns = [.. dto.IgnorePatterns ?? []],
        };
    }

    public static LayoutProfileDto ToDto(LayoutProfile profile, int schemaVersion, long revision) => new()
    {
        SchemaVersion = schemaVersion,
        Revision = revision,
        Id = profile.Id.Value,
        DisplayName = profile.DisplayName,
        Fingerprint = [.. profile.Fingerprint],
        InvoiceStartPattern = profile.InvoiceStartPattern,
        HeaderFields = [.. profile.HeaderFields.Select(rule => new HeaderFieldDto { Field = rule.Field, Pattern = rule.Pattern })],
        DateFormat = profile.DateFormat,
        AmountSeparator = profile.AmountSeparator,
        ItemWeightSeparator = profile.ItemWeightSeparator,
        DefaultCurrency = profile.DefaultCurrency,
        Addresses = new LayoutAddressesDto
        {
            HeadingPattern = profile.Addresses.HeadingPattern,
            DeliveryColumnText = profile.Addresses.DeliveryColumnText,
            CountryLinePattern = profile.Addresses.CountryLinePattern,
            MaxLines = profile.Addresses.MaxLines,
        },
        ItemTable = new LayoutItemTableDto
        {
            StartPattern = profile.ItemTable.StartPattern,
            EndPattern = profile.ItemTable.EndPattern,
            RowPattern = profile.ItemTable.RowPattern,
            RowStartMaxLeft = profile.ItemTable.RowStartMaxLeft,
            WeightPattern = profile.ItemTable.WeightPattern,
            SetHeaderPattern = profile.ItemTable.SetHeaderPattern,
            OriginMinLeft = profile.ItemTable.OriginMinLeft,
            PreferentialMark = profile.ItemTable.PreferentialMark,
            NonPreferentialMark = profile.ItemTable.NonPreferentialMark,
            ContinuationMinIndent = profile.ItemTable.ContinuationMinIndent,
        },
        Statement = new LayoutStatementDto
        {
            StartPattern = profile.Statement.StartPattern,
            EndPattern = profile.Statement.EndPattern,
            MaxLines = profile.Statement.MaxLines,
        },
        IgnorePatterns = [.. profile.IgnorePatterns],
    };

    private static HeaderFieldRule ToDomain(HeaderFieldDto dto, int index) => new(
        dto.Field ?? throw new MappingException($"headerFields[{index}].field"),
        dto.Pattern ?? string.Empty);

    private static AddressRules ToDomain(LayoutAddressesDto dto)
    {
        var defaults = new AddressRules();
        return new AddressRules
        {
            HeadingPattern = dto.HeadingPattern ?? string.Empty,
            DeliveryColumnText = dto.DeliveryColumnText ?? string.Empty,
            CountryLinePattern = dto.CountryLinePattern ?? string.Empty,
            MaxLines = dto.MaxLines ?? defaults.MaxLines,
        };
    }

    private static ItemTableRules ToDomain(LayoutItemTableDto dto)
    {
        var defaults = new ItemTableRules();
        return new ItemTableRules
        {
            StartPattern = dto.StartPattern ?? string.Empty,
            EndPattern = dto.EndPattern ?? string.Empty,
            RowPattern = dto.RowPattern ?? string.Empty,
            RowStartMaxLeft = dto.RowStartMaxLeft ?? defaults.RowStartMaxLeft,
            WeightPattern = dto.WeightPattern ?? string.Empty,
            SetHeaderPattern = dto.SetHeaderPattern ?? string.Empty,
            OriginMinLeft = dto.OriginMinLeft ?? defaults.OriginMinLeft,
            PreferentialMark = dto.PreferentialMark ?? string.Empty,
            NonPreferentialMark = dto.NonPreferentialMark ?? string.Empty,
            ContinuationMinIndent = dto.ContinuationMinIndent ?? defaults.ContinuationMinIndent,
        };
    }
}

using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Storage.Json.Dtos;

namespace ZollAusfuhr.Storage.Json.Mapping;

internal static class GlobalSettingsMapper
{
    public static GlobalSettings ToDomain(GlobalSettingsDto dto)
    {
        var defaults = new FormatLimits();
        var limits = dto.Limits ?? new LimitsDto();
        return new GlobalSettings
        {
            EuMemberStates = [.. dto.EuMemberStates ?? []],
            CountryNames = Copy(dto.CountryNames),
            FederalStates = Copy(dto.FederalStates),
            CustomsOffices = Copy(dto.CustomsOffices),
            DeclarationConstants = Copy(dto.DeclarationConstants),
            Limits = new FormatLimits
            {
                InvoiceNumberMaxLength = limits.InvoiceNumberMaxLength ?? defaults.InvoiceNumberMaxLength,
                DescriptionMaxLength = limits.DescriptionMaxLength ?? defaults.DescriptionMaxLength,
                MaxDeclarationItems = limits.MaxDeclarationItems ?? defaults.MaxDeclarationItems,
                CompanyNumberMaxDigits = limits.CompanyNumberMaxDigits ?? defaults.CompanyNumberMaxDigits,
                BranchMaxDigits = limits.BranchMaxDigits ?? defaults.BranchMaxDigits,
                ContactNameMaxLength = limits.ContactNameMaxLength ?? defaults.ContactNameMaxLength,
                ContactPhoneMaxLength = limits.ContactPhoneMaxLength ?? defaults.ContactPhoneMaxLength,
                ContactEmailMaxLength = limits.ContactEmailMaxLength ?? defaults.ContactEmailMaxLength,
                SimplifiedProcedureMaxValueEur = limits.SimplifiedProcedureMaxValueEur ?? defaults.SimplifiedProcedureMaxValueEur,
                SimplifiedProcedureMaxGrossKg = limits.SimplifiedProcedureMaxGrossKg ?? defaults.SimplifiedProcedureMaxGrossKg,
            },
        };
    }

    public static GlobalSettingsDto ToDto(GlobalSettings settings, int schemaVersion, long revision) => new()
    {
        SchemaVersion = schemaVersion,
        Revision = revision,
        EuMemberStates = [.. settings.EuMemberStates],
        CountryNames = Copy(settings.CountryNames),
        FederalStates = Copy(settings.FederalStates),
        CustomsOffices = Copy(settings.CustomsOffices),
        DeclarationConstants = Copy(settings.DeclarationConstants),
        Limits = new LimitsDto
        {
            InvoiceNumberMaxLength = settings.Limits.InvoiceNumberMaxLength,
            DescriptionMaxLength = settings.Limits.DescriptionMaxLength,
            MaxDeclarationItems = settings.Limits.MaxDeclarationItems,
            CompanyNumberMaxDigits = settings.Limits.CompanyNumberMaxDigits,
            BranchMaxDigits = settings.Limits.BranchMaxDigits,
            ContactNameMaxLength = settings.Limits.ContactNameMaxLength,
            ContactPhoneMaxLength = settings.Limits.ContactPhoneMaxLength,
            ContactEmailMaxLength = settings.Limits.ContactEmailMaxLength,
            SimplifiedProcedureMaxValueEur = settings.Limits.SimplifiedProcedureMaxValueEur,
            SimplifiedProcedureMaxGrossKg = settings.Limits.SimplifiedProcedureMaxGrossKg,
        },
    };

    private static Dictionary<string, string> Copy(IReadOnlyDictionary<string, string>? source) =>
        source is null ? new(StringComparer.Ordinal) : new(source, StringComparer.Ordinal);
}

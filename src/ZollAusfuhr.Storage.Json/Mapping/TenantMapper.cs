using ZollAusfuhr.Domain.Tenants;
using ZollAusfuhr.Domain.ValueObjects;
using ZollAusfuhr.Storage.Json.Dtos;

namespace ZollAusfuhr.Storage.Json.Mapping;

/// <summary>Converts between the tenant file format and the domain model. Missing values become defaults.</summary>
internal static class TenantMapper
{
    public static Tenant ToDomain(TenantDto dto, TenantId id) => new(id)
    {
        DisplayName = dto.DisplayName ?? string.Empty,
        LegalName = dto.LegalName ?? string.Empty,
        Logo = string.IsNullOrWhiteSpace(dto.Logo) ? null : dto.Logo,
        MarkerTexts = [.. dto.MarkerTexts ?? []],
        Letterheads = [.. dto.Letterheads ?? []],
        CustomsSoftware = ToDomain(dto.CustomsSoftware ?? new CustomsSoftwareDto()),
        Contact = new ContactSettings
        {
            Name = dto.Contact?.Name ?? string.Empty,
            Phone = dto.Contact?.Phone ?? string.Empty,
            Email = dto.Contact?.Email ?? string.Empty,
        },
        Storage = new StorageSettings
        {
            DeclarationsFolder = dto.Storage?.Declarations ?? string.Empty,
            InvoicesFolder = dto.Storage?.Invoices ?? string.Empty,
            InvoiceFileNamePattern = dto.Storage?.InvoiceFileName ?? new StorageSettings().InvoiceFileNamePattern,
            XmlArchiveFolder = dto.Storage?.XmlArchive ?? string.Empty,
            FormerServers = [.. dto.Storage?.FormerServers ?? []],
        },
        GoodsLocations = [.. (dto.GoodsLocations ?? []).Select(ToDomain)],
        DestinationCountries = [.. (dto.DestinationCountries ?? []).Select(ToDomain)],
        Presentation = PresentationMapper.ToDomain(dto.Presentation ?? new PresentationDto()),
        Preference = ToDomain(dto.Preference ?? new PreferenceDto()),
        Layouts = [.. dto.Layouts ?? []],
        Rules = RulesMapper.ToDomain(dto.Rules ?? new RulesDto()),
    };

    public static TenantDto ToDto(Tenant tenant, int schemaVersion, long revision) => new()
    {
        SchemaVersion = schemaVersion,
        Revision = revision,
        Id = tenant.Id.Value,
        DisplayName = tenant.DisplayName,
        LegalName = tenant.LegalName,
        Logo = tenant.Logo,
        MarkerTexts = [.. tenant.MarkerTexts],

        // Left out while empty: versions before the field refuse a file that has it.
        Letterheads = tenant.Letterheads.Count == 0 ? null : [.. tenant.Letterheads],
        CustomsSoftware = ToDto(tenant.CustomsSoftware),
        Contact = new ContactDto { Name = tenant.Contact.Name, Phone = tenant.Contact.Phone, Email = tenant.Contact.Email },
        Storage = new StorageDto
        {
            Declarations = tenant.Storage.DeclarationsFolder,
            Invoices = tenant.Storage.InvoicesFolder,
            InvoiceFileName = tenant.Storage.InvoiceFileNamePattern,
            XmlArchive = tenant.Storage.XmlArchiveFolder.Length == 0 ? null : tenant.Storage.XmlArchiveFolder,

            // Left out while empty: versions before the field refuse a file that has it.
            FormerServers = tenant.Storage.FormerServers.Count == 0 ? null : [.. tenant.Storage.FormerServers],
        },
        GoodsLocations = [.. tenant.GoodsLocations.Select(ToDto)],
        DestinationCountries = [.. tenant.DestinationCountries.Select(ToDto)],
        Presentation = PresentationMapper.ToDto(tenant.Presentation),
        Preference = ToDto(tenant.Preference),
        Layouts = [.. tenant.Layouts],
        Rules = RulesMapper.ToDto(tenant.Rules),
    };

    private static CustomsSoftwareSettings ToDomain(CustomsSoftwareDto dto) => new()
    {
        CompanyNumber = dto.CompanyNumber ?? string.Empty,
        PartnerNumber = dto.PartnerNumber ?? string.Empty,
        CustomerNumber = dto.CustomerNumber ?? string.Empty,
        Eori = dto.Eori ?? string.Empty,
        Branch = dto.Branch ?? string.Empty,
    };

    private static CustomsSoftwareDto ToDto(CustomsSoftwareSettings settings) => new()
    {
        CompanyNumber = settings.CompanyNumber,
        PartnerNumber = settings.PartnerNumber,
        CustomerNumber = settings.CustomerNumber,
        Eori = settings.Eori,
        Branch = settings.Branch,
    };

    private static GoodsLocation ToDomain(GoodsLocationDto dto) => new()
    {
        Name = dto.Name ?? string.Empty,
        Addition = dto.Addition ?? string.Empty,
        Street = dto.Street ?? string.Empty,
        PostalCode = dto.PostalCode ?? string.Empty,
        City = dto.City ?? string.Empty,
        ExportCustomsOffice = dto.ExportCustomsOffice ?? string.Empty,
        IsDefault = dto.IsDefault,
        HolidayRegion = dto.HolidayRegion ?? string.Empty,
    };

    private static GoodsLocationDto ToDto(GoodsLocation location) => new()
    {
        Name = location.Name,
        Addition = location.Addition,
        Street = location.Street,
        PostalCode = location.PostalCode,
        City = location.City,
        ExportCustomsOffice = location.ExportCustomsOffice,
        IsDefault = location.IsDefault,
        HolidayRegion = location.HolidayRegion,
    };

    private static DestinationCountry ToDomain(DestinationCountryDto dto) => new()
    {
        Country = dto.Country ?? string.Empty,
        ExitCustomsOffice = dto.ExitCustomsOffice ?? string.Empty,
        Transit = [.. dto.Transit ?? []],
        TransportMode = dto.TransportMode ?? string.Empty,
        Preference = dto.Preference is null
            ? null
            : new DestinationPreference(
                dto.Preference.Mode ?? throw new MappingException("destinationCountries.preference.mode"),
                dto.Preference.Language ?? string.Empty)
            {
                Statement = string.IsNullOrWhiteSpace(dto.Preference.Statement) ? null : dto.Preference.Statement,
                AboveThresholdMode = dto.Preference.AboveThresholdMode,
            },
        Remark = dto.Remark ?? string.Empty,
    };

    private static DestinationCountryDto ToDto(DestinationCountry destination) => new()
    {
        Country = destination.Country,
        ExitCustomsOffice = destination.ExitCustomsOffice,
        Transit = [.. destination.Transit],
        TransportMode = destination.TransportMode,
        Preference = destination.Preference is null
            ? null
            : new DestinationPreferenceDto
            {
                Mode = destination.Preference.Mode,
                Language = destination.Preference.Language,
                Statement = destination.Preference.Statement,
                AboveThresholdMode = destination.Preference.AboveThresholdMode,
            },
        Remark = destination.Remark,
    };

    private static PreferenceSettings ToDomain(PreferenceDto dto)
    {
        var defaults = new PreferenceSettings();
        return new PreferenceSettings
        {
            DefaultMode = dto.DefaultMode ?? defaults.DefaultMode,
            DefaultLanguage = dto.DefaultLanguage ?? defaults.DefaultLanguage,
            ValueThresholdEur = dto.ValueThresholdEur,
            AboveThresholdMode = dto.AboveThresholdMode ?? defaults.AboveThresholdMode,
            Statements = new Dictionary<string, string>(dto.Statements ?? [], StringComparer.Ordinal),
        };
    }

    private static PreferenceDto ToDto(PreferenceSettings settings) => new()
    {
        DefaultMode = settings.DefaultMode,
        DefaultLanguage = settings.DefaultLanguage,
        ValueThresholdEur = settings.ValueThresholdEur,
        AboveThresholdMode = settings.AboveThresholdMode,
        Statements = new Dictionary<string, string>(settings.Statements, StringComparer.Ordinal),
    };
}

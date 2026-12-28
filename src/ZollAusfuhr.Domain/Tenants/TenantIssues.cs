using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Validation issues of tenant settings (codes TEN*).</summary>
public static class TenantIssues
{
    /// <summary>TEN001: the display name is missing.</summary>
    public static readonly IssueDefinition DisplayNameMissing = new("TEN001", Severity.Error, "Validation_TenantDisplayNameMissing");

    /// <summary>TEN002: a value is still a placeholder (contains <c>TODO</c>).</summary>
    public static readonly IssueDefinition PlaceholderValue = new("TEN002", Severity.Error, "Validation_TenantPlaceholderValue");

    /// <summary>TEN003: the company number in the customs software is not 1 to 3 digits.</summary>
    public static readonly IssueDefinition CompanyNumberInvalid = new("TEN003", Severity.Error, "Validation_TenantCompanyNumberInvalid");

    /// <summary>TEN004: the participant number of the customs software is missing.</summary>
    public static readonly IssueDefinition PartnerNumberMissing = new("TEN004", Severity.Error, "Validation_TenantPartnerNumberMissing");

    /// <summary>TEN005: the customer number of the customs software is missing.</summary>
    public static readonly IssueDefinition CustomerNumberMissing = new("TEN005", Severity.Error, "Validation_TenantCustomerNumberMissing");

    /// <summary>TEN006: the EORI number is invalid.</summary>
    public static readonly IssueDefinition EoriInvalid = new("TEN006", Severity.Error, "Validation_TenantEoriInvalid");

    /// <summary>TEN007: the branch number is not 1 to 4 digits.</summary>
    public static readonly IssueDefinition BranchInvalid = new("TEN007", Severity.Error, "Validation_TenantBranchInvalid");

    /// <summary>TEN008: the contact name is missing or too long.</summary>
    public static readonly IssueDefinition ContactNameInvalid = new("TEN008", Severity.Error, "Validation_TenantContactNameInvalid");

    /// <summary>TEN009: the contact phone number is missing or too long.</summary>
    public static readonly IssueDefinition ContactPhoneInvalid = new("TEN009", Severity.Error, "Validation_TenantContactPhoneInvalid");

    /// <summary>TEN010: the contact e-mail address is missing or malformed.</summary>
    public static readonly IssueDefinition ContactEmailInvalid = new("TEN010", Severity.Error, "Validation_TenantContactEmailInvalid");

    /// <summary>TEN011: an output folder is missing.</summary>
    public static readonly IssueDefinition StorageFolderMissing = new("TEN011", Severity.Error, "Validation_TenantStorageFolderMissing");

    /// <summary>TEN012: the invoice file name pattern lacks <c>{InvoiceNo}</c> or contains invalid characters.</summary>
    public static readonly IssueDefinition FileNamePatternInvalid = new("TEN012", Severity.Error, "Validation_TenantFileNamePatternInvalid");

    /// <summary>TEN013: no goods location is configured.</summary>
    public static readonly IssueDefinition GoodsLocationMissing = new("TEN013", Severity.Error, "Validation_TenantGoodsLocationMissing");

    /// <summary>TEN014: not exactly one goods location is marked as default.</summary>
    public static readonly IssueDefinition DefaultGoodsLocationNotUnique = new("TEN014", Severity.Error, "Validation_TenantDefaultGoodsLocationNotUnique");

    /// <summary>TEN015: the address of a goods location is incomplete.</summary>
    public static readonly IssueDefinition GoodsLocationAddressIncomplete = new("TEN015", Severity.Error, "Validation_TenantGoodsLocationAddressIncomplete");

    /// <summary>TEN016: the export customs office of a goods location is invalid.</summary>
    public static readonly IssueDefinition ExportCustomsOfficeInvalid = new("TEN016", Severity.Error, "Validation_TenantExportCustomsOfficeInvalid");

    /// <summary>TEN017: the holiday region of a goods location is not a German federal state code.</summary>
    public static readonly IssueDefinition HolidayRegionInvalid = new("TEN017", Severity.Error, "Validation_TenantHolidayRegionInvalid");

    /// <summary>TEN018: a destination country code is invalid.</summary>
    public static readonly IssueDefinition DestinationCountryInvalid = new("TEN018", Severity.Error, "Validation_TenantDestinationCountryInvalid");

    /// <summary>TEN019: a destination country is an EU member state.</summary>
    public static readonly IssueDefinition DestinationCountryIsEuMember = new("TEN019", Severity.Error, "Validation_TenantDestinationCountryIsEuMember");

    /// <summary>TEN020: a destination country is configured twice.</summary>
    public static readonly IssueDefinition DestinationCountryDuplicate = new("TEN020", Severity.Error, "Validation_TenantDestinationCountryDuplicate");

    /// <summary>TEN021: the exit customs office of a destination is invalid.</summary>
    public static readonly IssueDefinition ExitCustomsOfficeInvalid = new("TEN021", Severity.Error, "Validation_TenantExitCustomsOfficeInvalid");

    /// <summary>TEN022: a transit country code is invalid.</summary>
    public static readonly IssueDefinition TransitCountryInvalid = new("TEN022", Severity.Error, "Validation_TenantTransitCountryInvalid");

    /// <summary>TEN023: the inland mode of transport is not a single digit.</summary>
    public static readonly IssueDefinition TransportModeInvalid = new("TEN023", Severity.Error, "Validation_TenantTransportModeInvalid");

    /// <summary>TEN024: a statement text required by a preference mode in use is missing.</summary>
    public static readonly IssueDefinition PreferenceStatementMissing = new("TEN024", Severity.Error, "Validation_TenantPreferenceStatementMissing");

    /// <summary>TEN025: preference without authorisation is used but no value threshold is set.</summary>
    public static readonly IssueDefinition PreferenceThresholdMissing = new("TEN025", Severity.Error, "Validation_TenantPreferenceThresholdMissing");

    /// <summary>TEN026: the mode above the threshold prints a statement that is not allowed there (must be movement certificate, registered exporter or none).</summary>
    public static readonly IssueDefinition AboveThresholdModeInvalid = new("TEN026", Severity.Error, "Validation_TenantAboveThresholdModeInvalid");

    /// <summary>TEN027: a statement language other than <c>de</c> or <c>en</c> is used.</summary>
    public static readonly IssueDefinition PreferenceLanguageUnsupported = new("TEN027", Severity.Error, "Validation_TenantPreferenceLanguageUnsupported");

    /// <summary>TEN028: the presentation settings are inconsistent.</summary>
    public static readonly IssueDefinition PresentationSettingsInvalid = new("TEN028", Severity.Error, "Validation_TenantPresentationSettingsInvalid");

    /// <summary>TEN029: the freight item pattern is not a valid regular expression.</summary>
    public static readonly IssueDefinition FreightPatternInvalid = new("TEN029", Severity.Error, "Validation_TenantFreightPatternInvalid");

    /// <summary>TEN030: a package text lacks the placeholder <c>{0}</c>.</summary>
    public static readonly IssueDefinition PackagesTextInvalid = new("TEN030", Severity.Error, "Validation_TenantPackagesTextInvalid");

    /// <summary>TEN031: the default federal state of origin is invalid.</summary>
    public static readonly IssueDefinition DefaultFederalStateInvalid = new("TEN031", Severity.Error, "Validation_TenantDefaultFederalStateInvalid");

    /// <summary>TEN032: the Incoterm fallback is invalid.</summary>
    public static readonly IssueDefinition IncotermFallbackInvalid = new("TEN032", Severity.Error, "Validation_TenantIncotermFallbackInvalid");

    /// <summary>TEN033: a tolerance or the load carrier weight is negative.</summary>
    public static readonly IssueDefinition NumberNegative = new("TEN033", Severity.Error, "Validation_TenantNumberNegative");

    /// <summary>TEN034: a special-unit HS prefix is not 1 to 8 digits.</summary>
    public static readonly IssueDefinition SpecialUnitPrefixInvalid = new("TEN034", Severity.Error, "Validation_TenantSpecialUnitPrefixInvalid");

    /// <summary>TEN035: the configured logo file does not exist.</summary>
    public static readonly IssueDefinition LogoMissing = new("TEN035", Severity.Warning, "Validation_TenantLogoMissing");

    /// <summary>TEN036: no marker texts are configured, so the tenant check of loaded invoices is off.</summary>
    public static readonly IssueDefinition MarkerTextsMissing = new("TEN036", Severity.Info, "Validation_TenantMarkerTextsMissing");

    /// <summary>TEN037: no layout profile is assigned.</summary>
    public static readonly IssueDefinition LayoutMissing = new("TEN037", Severity.Warning, "Validation_TenantLayoutMissing");

    /// <summary>TEN038: a customs office is not in the global catalogue.</summary>
    public static readonly IssueDefinition CustomsOfficeUnknown = new("TEN038", Severity.Warning, "Validation_TenantCustomsOfficeUnknown");

    /// <summary>TEN039: a text contains control characters such as line breaks.</summary>
    public static readonly IssueDefinition TextContainsControlCharacters = new("TEN039", Severity.Error, "Validation_TenantTextContainsControlCharacters");

    /// <summary>TEN040: two goods locations have the same name; only the first could ever be chosen.</summary>
    public static readonly IssueDefinition GoodsLocationNameDuplicate = new("TEN040", Severity.Error, "Validation_TenantGoodsLocationNameDuplicate");

    /// <summary>TEN041: a storage folder is not a full path.</summary>
    public static readonly IssueDefinition StorageFolderNotFull = new("TEN041", Severity.Error, "Validation_TenantStorageFolderNotFull");

    /// <summary>TEN042: the copies of the declaration files would go into the folder the customs software reads.</summary>
    public static readonly IssueDefinition ArchiveIsImportFolder = new("TEN042", Severity.Error, "Validation_TenantArchiveIsImportFolder");

    /// <summary>TEN043: a line of the letterheads does not begin with the fingerprint of a picture.</summary>
    public static readonly IssueDefinition LetterheadInvalid = new("TEN043", Severity.Error, "Validation_TenantLetterheadInvalid");
}

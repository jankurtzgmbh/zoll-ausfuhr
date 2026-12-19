using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Configuration;

/// <summary>Validation issues of the global settings (codes GLB*).</summary>
public static class GlobalSettingsIssues
{
    /// <summary>GLB001: an EU member state code is not a valid ISO country code.</summary>
    public static readonly IssueDefinition EuMemberInvalid = new("GLB001", Severity.Error, "Validation_GlobalEuMemberInvalid");

    /// <summary>GLB002: a country name maps to an invalid ISO country code.</summary>
    public static readonly IssueDefinition CountryNameInvalid = new("GLB002", Severity.Error, "Validation_GlobalCountryNameInvalid");

    /// <summary>GLB003: a federal state entry has an invalid code or no name.</summary>
    public static readonly IssueDefinition FederalStateInvalid = new("GLB003", Severity.Error, "Validation_GlobalFederalStateInvalid");

    /// <summary>GLB004: a customs office entry has an invalid number.</summary>
    public static readonly IssueDefinition CustomsOfficeInvalid = new("GLB004", Severity.Error, "Validation_GlobalCustomsOfficeInvalid");

    /// <summary>GLB005: a format limit is not positive.</summary>
    public static readonly IssueDefinition LimitInvalid = new("GLB005", Severity.Error, "Validation_GlobalLimitInvalid");

    /// <summary>GLB006: the list of EU member states is empty.</summary>
    public static readonly IssueDefinition EuMembersMissing = new("GLB006", Severity.Error, "Validation_GlobalEuMembersMissing");

    /// <summary>GLB007: the maximum number of items of a declaration is above what the target format allows.</summary>
    public static readonly IssueDefinition MaxItemsAboveFormat = new("GLB007", Severity.Error, "Validation_GlobalMaxItemsAboveFormat");
}

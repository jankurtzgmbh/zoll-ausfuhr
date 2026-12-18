using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Calendar;

/// <summary>Validation issues of the presentation date (codes PRES*).</summary>
public static class PresentationIssues
{
    /// <summary>PRES001: the presentation date lies in the past.</summary>
    public static readonly IssueDefinition DateInPast =
        new("PRES001", Severity.Error, "Validation_PresentationDateInPast");

    /// <summary>PRES002: the presentation date is not a working day.</summary>
    public static readonly IssueDefinition DateNotWorkingDay =
        new("PRES002", Severity.Warning, "Validation_PresentationDateNotWorkingDay");

    /// <summary>PRES003: the presentation date lies unusually far ahead.</summary>
    public static readonly IssueDefinition DateFarAhead =
        new("PRES003", Severity.Warning, "Validation_PresentationDateFarAhead");
}

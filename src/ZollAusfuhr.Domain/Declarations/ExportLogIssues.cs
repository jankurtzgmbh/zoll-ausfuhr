using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>Findings from the export log of a tenant, raised when an export is prepared (not when a declaration is put together).</summary>
public static class ExportLogIssues
{
    /// <summary>An invoice of the declaration was exported before: the export log of the tenant knows its number.</summary>
    public static readonly IssueDefinition AlreadyExported = new("EXP013", Severity.Warning, "Validation_DeclarationAlreadyExported");

    /// <summary>Part of the export log could not be read and was left out (a damaged last line or a file that is too large): an invoice declared before may not be recognised.</summary>
    public static readonly IssueDefinition LogIncomplete = new("EXP018", Severity.Warning, "Validation_ExportLogIncomplete");

    /// <summary>The customs exchange rate of another month than the month of the export is used (the goods are presented in the following month, or the rate day was given by hand).</summary>
    public static readonly IssueDefinition RateMonthDiffers = new("EXP019", Severity.Info, "Validation_ExportRateMonthDiffers");
}

using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>Findings from the export log of a tenant, raised when an export is prepared (not when a declaration is put together).</summary>
public static class ExportLogIssues
{
    /// <summary>An invoice of the declaration was exported before: the export log of the tenant knows its number.</summary>
    public static readonly IssueDefinition AlreadyExported = new("EXP013", Severity.Warning, "Validation_DeclarationAlreadyExported");
}

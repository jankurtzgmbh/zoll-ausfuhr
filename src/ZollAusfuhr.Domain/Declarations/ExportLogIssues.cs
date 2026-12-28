using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Declarations;

/// <summary>Findings from the export log of a tenant, raised when an export is prepared (not when a declaration is put together).</summary>
public static class ExportLogIssues
{
    /// <summary>An invoice of the declaration was exported before: the export log of the tenant knows its number.</summary>
    public static readonly IssueDefinition AlreadyExported = new("EXP013", Severity.Warning, "Validation_DeclarationAlreadyExported");

    /// <summary>
    /// An invoice of the declaration was exported before and that export was entered by hand as not in the customs software: if the entry
    /// was a mistake, another export declares the invoice twice.
    /// </summary>
    public static readonly IssueDefinition ExportedAndNotImported = new("EXP025", Severity.Warning, "Validation_DeclarationExportedAndNotImported");

    /// <summary>The last line of the export log is damaged (an interrupted write) and was left out: an invoice declared before may not be recognised.</summary>
    public static readonly IssueDefinition LogIncomplete = new("EXP018", Severity.Warning, "Validation_ExportLogIncomplete");

    /// <summary>The archive copies of the declaration files would go into the folder the customs software reads: it would import each declaration twice.</summary>
    public static readonly IssueDefinition ArchiveInOutputFolder = new("EXP023", Severity.Error, "Validation_ArchiveInOutputFolder");

    /// <summary>The folder the customs software reads does not exist or cannot be reached: a file in a folder made for it would never be imported.</summary>
    public static readonly IssueDefinition ImportFolderMissing = new("EXP024", Severity.Error, "Validation_ImportFolderMissing");

    /// <summary>The customs exchange rate of another month than the month of the export is used (the goods are presented in the following month, or the rate day was given by hand).</summary>
    public static readonly IssueDefinition RateMonthDiffers = new("EXP019", Severity.Info, "Validation_ExportRateMonthDiffers");

    /// <summary>
    /// An earlier export of an invoice of the declaration was interrupted after it began: its declaration file may be with the customs
    /// software or not. The export stops until somebody has looked in the customs software and cleared it (<c>declaration resolve</c>);
    /// accepting warnings does not lift it.
    /// </summary>
    public static readonly IssueDefinition ExportOpen = new("EXP020", Severity.Error, "Validation_DeclarationExportOpen");

    /// <summary>As <see cref="ExportOpen"/>, but the declaration file of the open export is still in the output folder: it is published and waits for the customs software.</summary>
    public static readonly IssueDefinition ExportOpenFileWaiting = new("EXP021", Severity.Error, "Validation_DeclarationExportOpenFileWaiting");

    /// <summary>As <see cref="ExportOpen"/>, but it cannot be told whether the declaration file is still in the output folder (folder not reachable, access denied).</summary>
    public static readonly IssueDefinition ExportOpenFolderUnknown = new("EXP022", Severity.Error, "Validation_DeclarationExportOpenFolderUnknown");
}

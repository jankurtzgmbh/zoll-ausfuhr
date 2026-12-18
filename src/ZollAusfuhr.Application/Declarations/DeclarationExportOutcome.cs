using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The result of an export: the check of the invoices, the findings of putting the declarations together, and the files.</summary>
/// <param name="Check">The invoices as read and checked.</param>
/// <param name="BuildIssues">Findings of the declaration (<c>EXP001</c> and following), for all declarations.</param>
/// <param name="Files">The paths of the files that were written; empty if the export was blocked.</param>
/// <param name="WarningsUnconfirmed">The declarations could be built, but warnings remain that the user has not accepted; nothing was written.</param>
public sealed record DeclarationExportOutcome(
    InvoiceCheckReport Check, IReadOnlyList<ValidationIssue> BuildIssues, IReadOnlyList<string> Files, bool WarningsUnconfirmed = false)
{
    /// <summary>Gets a value indicating whether files were written.</summary>
    public bool Exported => Files.Count > 0;
}

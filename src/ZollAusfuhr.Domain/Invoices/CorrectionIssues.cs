using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Invoices;

/// <summary>Findings when the plan for the correction of an invoice PDF is made (specification 9).</summary>
public static class CorrectionIssues
{
    /// <summary>The invoice shows no place next to which a missing entry (gross mass with load carriers, packages, statement) can be written.</summary>
    public static readonly IssueDefinition NoPlaceFound = new("COR001", Severity.Warning, "Validation_CorrectionNoPlaceFound");

    /// <summary>The preference statement needs more lines than the invoice has room for, even in the smallest font size (the lines extend below the old text if there is room).</summary>
    public static readonly IssueDefinition StatementTooLong = new("COR002", Severity.Warning, "Validation_CorrectionStatementTooLong");

    /// <summary>A preference statement applies but neither the destination country, the tenant nor the invoice has a text for it.</summary>
    public static readonly IssueDefinition StatementTextMissing = new("COR003", Severity.Warning, "Validation_CorrectionStatementTextMissing");

    /// <summary>The end of the printed preference statement cannot be told (no closing pattern or end of sentence); it is neither removed nor replaced.</summary>
    public static readonly IssueDefinition StatementBoundaryUnclear = new("COR004", Severity.Warning, "Validation_CorrectionStatementBoundaryUnclear");

    /// <summary>A new text would run into printed text or over the page edge; it is not written.</summary>
    public static readonly IssueDefinition TextWouldCollide = new("COR005", Severity.Warning, "Validation_CorrectionTextWouldCollide");
}

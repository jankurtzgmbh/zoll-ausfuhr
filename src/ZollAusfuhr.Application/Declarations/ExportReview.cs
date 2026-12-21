using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Declarations;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>
/// What an export of a document would do, found out without writing anything: the invoices as checked, every finding of the check, the
/// declarations and the correction of the invoice file, and the declarations themselves for the summary of the export dialog.
/// </summary>
/// <param name="Check">The invoices as read and checked.</param>
/// <param name="Issues">Findings of the declarations, of the export log and of the correction planning, for all declarations.</param>
/// <param name="Declarations">The declarations that the export would write; empty if the document is blocked by findings.</param>
public sealed record ExportReview(InvoiceCheckReport Check, IReadOnlyList<ValidationIssue> Issues, IReadOnlyList<ExportDeclaration> Declarations)
{
    /// <summary>Gets what would be corrected on the invoice file; empty if it needs no correction or the document is blocked.</summary>
    public IReadOnlyList<Corrections.CorrectionKind> Corrections { get; init; } = [];

    /// <summary>
    /// Gets the preference that applies to each declaration, in the order of <see cref="Declarations"/>: the rule of the destination country or,
    /// above the value limit of the statement without authorisation, what is configured for that country. Empty if the document is blocked.
    /// </summary>
    public IReadOnlyList<Domain.Tenants.PreferenceMode> Preferences { get; init; } = [];

    /// <summary>
    /// Gets the stamp of what the export would write (declaration files, corrected invoice, exchange rates, warnings); empty if the document is
    /// blocked. Give it to the export as <see cref="ExportInput.ReviewStamp"/> when the user releases this review.
    /// </summary>
    public string Stamp { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether the export can be released: declarations exist and no finding is an error.</summary>
    public bool CanExport => Declarations.Count > 0;
}

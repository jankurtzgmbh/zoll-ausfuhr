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

    /// <summary>
    /// Gets a value indicating whether nothing was written because the export would no longer write what the released review showed
    /// (<see cref="ExportInput.ReviewStamp"/>): the document, the settings, the date, a rate or the warnings changed in between.
    /// </summary>
    public bool ReviewChanged { get; init; }

    /// <summary>
    /// Gets the problems with the export log after the files were written. The files stay and the export is open: the log is what warns
    /// about a second export of an invoice, so these errors have to be cleared.
    /// </summary>
    public IReadOnlyList<OperationError> FollowUpErrors { get; init; } = [];

    /// <summary>
    /// Gets what could not be remembered after the files were written (items, exit customs offices). The export is complete and recorded; the
    /// value is only asked for again next time.
    /// </summary>
    public IReadOnlyList<OperationError> LearningErrors { get; init; } = [];

    /// <summary>Gets the path of the corrected invoice file that was written with the declarations; <see langword="null"/> if the export does not write the invoice.</summary>
    public string? InvoiceFile { get; init; }

    /// <summary>Gets the paths of the archive copies of the declaration files (same name as the invoice file, ending <c>.xml</c>); empty if the export was blocked.</summary>
    public IReadOnlyList<string> ArchiveFiles { get; init; } = [];

    /// <summary>Gets what was corrected on the invoice (gross mass, packages, statement, …); empty if the invoice needed no correction.</summary>
    public IReadOnlyList<Corrections.CorrectionKind> Corrections { get; init; } = [];

    /// <summary>Gets the fonts in which the corrected invoice shows new text; empty if no text was inserted.</summary>
    public IReadOnlyList<string> EmbeddedFonts { get; init; } = [];

    /// <summary>Gets what was remembered about the items of the invoices; <see langword="null"/> if nothing was written.</summary>
    public Items.LearnResult? LearnedItems { get; init; }

    /// <summary>Gets the destination countries whose exit customs office was remembered from the entry of the user.</summary>
    public IReadOnlyList<string> LearnedExitCountries { get; init; } = [];
}

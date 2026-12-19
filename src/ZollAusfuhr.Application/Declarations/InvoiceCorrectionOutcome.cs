using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The result of correcting an invoice file on its own, without declaration files, log entry or learning.</summary>
/// <param name="Check">The invoices as read and checked.</param>
/// <param name="Issues">Findings of the declaration and of the correction planning, for all declarations.</param>
public sealed record InvoiceCorrectionOutcome(InvoiceCheckReport Check, IReadOnlyList<ValidationIssue> Issues)
{
    /// <summary>Gets a value indicating whether the check or the declaration still has warnings the user has not accepted.</summary>
    public bool WarningsUnconfirmed { get; init; }

    /// <summary>Gets the path of the corrected invoice file; <see langword="null"/> if nothing was written.</summary>
    public string? InvoiceFile { get; init; }

    /// <summary>Gets what was corrected on the invoice; empty if the invoice needed no correction.</summary>
    public IReadOnlyList<CorrectionKind> Corrections { get; init; } = [];

    /// <summary>Gets the fonts in which the corrected invoice shows new text; empty if no text was inserted.</summary>
    public IReadOnlyList<string> EmbeddedFonts { get; init; } = [];

    /// <summary>Gets a value indicating whether the corrected file was written.</summary>
    public bool Written => InvoiceFile is not null;
}

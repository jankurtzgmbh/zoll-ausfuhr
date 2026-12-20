using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Declarations;

/// <summary>The corrected invoice file as the export would write it, held in memory: nothing is written, logged or remembered.</summary>
/// <param name="Check">The invoices as read and checked.</param>
/// <param name="Issues">Findings of the declaration and of the correction planning, for all declarations.</param>
public sealed record CorrectionPreviewOutcome(InvoiceCheckReport Check, IReadOnlyList<ValidationIssue> Issues)
{
    /// <summary>Gets a value indicating whether the check or the declaration still has warnings the user has not accepted.</summary>
    public bool WarningsUnconfirmed { get; init; }

    /// <summary>Gets the bytes of the corrected file (the original bytes if nothing needs correcting); <see langword="null"/> if no file was made.</summary>
    public byte[]? Content { get; init; }

    /// <summary>Gets what is corrected on the invoice; empty if the invoice needs no correction.</summary>
    public IReadOnlyList<CorrectionKind> Corrections { get; init; } = [];

    /// <summary>Gets the places that change, on the original (removed text) and on the corrected file (new text).</summary>
    public IReadOnlyList<CorrectionChange> Changes { get; init; } = [];

    /// <summary>Gets the fonts in which the corrected invoice shows new text; empty if no text was inserted.</summary>
    public IReadOnlyList<string> EmbeddedFonts { get; init; } = [];

    /// <summary>Gets a value indicating whether a corrected file was made.</summary>
    public bool Made => Content is not null;
}

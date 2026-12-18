namespace ZollAusfuhr.Application.Corrections;

/// <summary>One change of the invoice: some printed text goes, some new text comes.</summary>
/// <param name="Kind">What is changed.</param>
/// <param name="Removals">The text that goes.</param>
/// <param name="Insertions">The text that comes.</param>
public sealed record CorrectionStep(CorrectionKind Kind, IReadOnlyList<TextRemoval> Removals, IReadOnlyList<TextInsertion> Insertions);

using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Corrections;

/// <summary>What has to change on one invoice, without any PDF code: the writer of the corrected file only carries it out.</summary>
/// <param name="Steps">The changes; empty if the invoice needs none.</param>
/// <param name="Issues">Findings of the planning (<c>COR…</c>); an entry that could not be planned is missing from the steps.</param>
public sealed record CorrectionPlan(IReadOnlyList<CorrectionStep> Steps, IReadOnlyList<ValidationIssue> Issues)
{
    /// <summary>Gets a value indicating whether the invoice needs no change.</summary>
    public bool IsEmpty => Steps.Count == 0;
}

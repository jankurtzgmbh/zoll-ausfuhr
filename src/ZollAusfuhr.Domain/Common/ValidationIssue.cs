namespace ZollAusfuhr.Domain.Common;

/// <summary>A business finding about data (missing, invalid or implausible value). Not an exception.</summary>
/// <param name="Severity">How serious the finding is.</param>
/// <param name="Code">The stable code documented in docs/validation-codes.md.</param>
/// <param name="MessageKey">The resource key of the German message.</param>
/// <param name="Field">The path of the affected field, e.g. <c>goodsLocations[0].exportCustomsOffice</c>.</param>
/// <param name="Arguments">Values inserted into the message, in order: text, whole numbers, <see cref="decimal"/> or
/// <see cref="DateOnly"/>. They stay typed; the message catalogue formats them for display (German format).</param>
public sealed record ValidationIssue(
    Severity Severity,
    string Code,
    string MessageKey,
    string Field,
    IReadOnlyList<object> Arguments)
{
    /// <summary>Gets an optional proposal for a corrected value.</summary>
    public string? Suggestion { get; init; }
}

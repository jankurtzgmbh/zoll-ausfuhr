namespace ZollAusfuhr.Domain.Common;

/// <summary>Describes one kind of <see cref="ValidationIssue"/>: its code, severity and message.</summary>
/// <param name="Code">The stable code, e.g. <c>TEN001</c>.</param>
/// <param name="Severity">The severity of every issue of this kind.</param>
/// <param name="MessageKey">The resource key of the German message.</param>
public sealed record IssueDefinition(string Code, Severity Severity, string MessageKey)
{
    /// <summary>Creates an issue of this kind.</summary>
    /// <param name="field">The path of the affected field.</param>
    /// <param name="arguments">Values inserted into the message, in order.</param>
    /// <returns>The issue.</returns>
    public ValidationIssue For(string field, params string[] arguments) =>
        new(Severity, Code, MessageKey, field, arguments);
}

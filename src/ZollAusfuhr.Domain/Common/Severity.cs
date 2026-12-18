namespace ZollAusfuhr.Domain.Common;

/// <summary>Severity of a <see cref="ValidationIssue"/>.</summary>
public enum Severity
{
    /// <summary>Information only; no action required.</summary>
    Info = 0,

    /// <summary>The user should check the value; work can continue.</summary>
    Warning = 1,

    /// <summary>The value must be fixed before the result can be used.</summary>
    Error = 2,
}

namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Finds the preference statement printed on an invoice.</summary>
public sealed record StatementRules
{
    /// <summary>Gets the pattern that the first words of the statement match.</summary>
    public string StartPattern { get; init; } = string.Empty;

    /// <summary>Gets the maximum number of lines of the statement.</summary>
    public int MaxLines { get; init; } = 8;
}

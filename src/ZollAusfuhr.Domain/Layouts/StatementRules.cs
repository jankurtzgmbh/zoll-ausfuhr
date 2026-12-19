namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Finds the preference statement printed on an invoice.</summary>
public sealed record StatementRules
{
    /// <summary>Gets the pattern that the first words of the statement match.</summary>
    public string StartPattern { get; init; } = string.Empty;

    /// <summary>
    /// Gets the pattern that the last line of the statement matches (e.g. its closing words). Empty: the statement ends at the end of
    /// a sentence, that is a line that ends in a full stop, a question or an exclamation mark, unless the word before it has at most
    /// three letters (<c>Nr.</c>, <c>No.</c>). A statement that does not end like this is not removed or replaced automatically.
    /// </summary>
    public string EndPattern { get; init; } = string.Empty;

    /// <summary>Gets the maximum number of lines of the statement.</summary>
    public int MaxLines { get; init; } = 8;
}

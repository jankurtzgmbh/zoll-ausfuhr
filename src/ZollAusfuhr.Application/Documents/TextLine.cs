namespace ZollAusfuhr.Application.Documents;

/// <summary>Words that stand on the same line of a page, ordered from left to right.</summary>
public sealed record TextLine
{
    /// <summary>Initialises a line.</summary>
    /// <param name="top">The distance of the baseline from the upper page edge in points.</param>
    /// <param name="words">The words from left to right.</param>
    public TextLine(double top, IReadOnlyList<TextWord> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        Top = top;
        Words = words;
        Text = string.Join(' ', words.Select(word => word.Text));
    }

    /// <summary>Gets the distance of the baseline from the upper page edge in points.</summary>
    public double Top { get; }

    /// <summary>Gets the words from left to right.</summary>
    public IReadOnlyList<TextWord> Words { get; }

    /// <summary>Gets the words joined by single spaces.</summary>
    public string Text { get; }
}

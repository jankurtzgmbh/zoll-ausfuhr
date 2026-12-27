namespace ZollAusfuhr.Application.Documents;

/// <summary>The text of a document with the position of every word.</summary>
/// <param name="Pages">The pages in document order.</param>
public sealed record DocumentText(IReadOnlyList<TextPage> Pages)
{
    /// <summary>
    /// Gets the SHA-256 hash of the file's bytes (upper-case hex), or null if the reader does not compute one. Two reads of the
    /// same path with the same fingerprint read the same file.
    /// </summary>
    public string? Fingerprint { get; init; }

    /// <summary>
    /// Gets the fingerprint of the picture at the top of the first page (the letterhead, if it is a picture), or null if there is none.
    /// The same picture has the same fingerprint in every document.
    /// </summary>
    public string? Letterhead { get; init; }

    /// <summary>
    /// Tells whether two reads are of the same file: the same fingerprint. Only if neither read has one, the text is compared
    /// instead (the same words at the same places; the text reader is deterministic).
    /// </summary>
    /// <param name="other">The other read.</param>
    /// <returns>True if both reads are of the same file.</returns>
    public bool IsSameFileAs(DocumentText other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Fingerprint is not null || other.Fingerprint is not null)
        {
            return string.Equals(Fingerprint, other.Fingerprint, StringComparison.Ordinal);
        }

        return Pages.Count == other.Pages.Count && Pages.Select(Flatten).SequenceEqual(other.Pages.Select(Flatten), StringComparer.Ordinal);
    }

    private static string Flatten(TextPage page) =>
        string.Join('|', page.Lines.SelectMany(line => line.Words).Select(word => FormattableString.Invariant($"{word.Text}@{word.Left:F2},{word.Top:F2},{word.FontSize:F2}")))
        + FormattableString.Invariant($"#{page.Number}");
}

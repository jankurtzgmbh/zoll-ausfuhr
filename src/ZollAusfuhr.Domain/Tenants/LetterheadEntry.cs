namespace ZollAusfuhr.Domain.Tenants;

/// <summary>
/// One line of <see cref="Tenant.Letterheads"/>: the fingerprint of the picture at the top of an invoice and, after a space, the file it
/// was taken from, e.g. <c>0123456789ABCDEF Rechnung.pdf</c>.
/// </summary>
public static class LetterheadEntry
{
    /// <summary>The number of hexadecimal digits of a fingerprint. It tells letterheads apart; it is no protection against a forged one.</summary>
    public const int FingerprintLength = 16;

    /// <summary>Reads the fingerprint of a line.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The fingerprint, or <see langword="null"/> if the line does not begin with one.</returns>
    public static string? FingerprintOf(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var first = line.Trim().Split(' ', 2)[0];
        return first.Length == FingerprintLength && first.All(char.IsAsciiHexDigit) ? first : null;
    }

    /// <summary>Puts a line together.</summary>
    /// <param name="fingerprint">The fingerprint.</param>
    /// <param name="source">The name of the file the letterhead was taken from.</param>
    /// <returns>The line.</returns>
    public static string Create(string fingerprint, string source) => $"{fingerprint} {source}".Trim();

    /// <summary>Tells whether a letterhead is among the lines.</summary>
    /// <param name="lines">The lines of the tenant.</param>
    /// <param name="fingerprint">The fingerprint of the letterhead; <see langword="null"/> if the document has none.</param>
    /// <returns><see langword="true"/> if one line has the fingerprint.</returns>
    public static bool Contains(IEnumerable<string> lines, string? fingerprint) =>
        fingerprint is not null && lines.Any(line => string.Equals(FingerprintOf(line), fingerprint, StringComparison.OrdinalIgnoreCase));
}

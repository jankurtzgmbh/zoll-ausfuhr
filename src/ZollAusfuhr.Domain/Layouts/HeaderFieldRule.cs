namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Reads one header value from a line.</summary>
/// <param name="Field">The value that is read.</param>
/// <param name="Pattern">A regular expression applied to each line; the group <c>value</c> is the result.</param>
public sealed record HeaderFieldRule(HeaderField Field, string Pattern);

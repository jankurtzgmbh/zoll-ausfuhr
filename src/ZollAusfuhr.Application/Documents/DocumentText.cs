namespace ZollAusfuhr.Application.Documents;

/// <summary>The text of a document with the position of every word.</summary>
/// <param name="Pages">The pages in document order.</param>
public sealed record DocumentText(IReadOnlyList<TextPage> Pages);

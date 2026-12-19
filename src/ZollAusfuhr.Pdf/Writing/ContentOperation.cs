using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>One operator of a content stream with its operands.</summary>
/// <param name="Operator">The operator, e.g. <c>Tj</c>.</param>
/// <param name="Operands">The operands in front of it.</param>
/// <param name="Start">The offset where the operation starts (the end of the previous one, so leading white space belongs to it).</param>
/// <param name="End">The offset just behind the operator.</param>
internal sealed record ContentOperation(string Operator, IReadOnlyList<IToken> Operands, int Start, int End);

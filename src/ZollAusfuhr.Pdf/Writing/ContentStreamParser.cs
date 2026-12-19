using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Tokenization.Scanner;
using UglyToad.PdfPig.Tokens;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Splits a decoded content stream into operations and remembers where each one stands, so that single operations can be replaced without touching the rest.</summary>
internal static class ContentStreamParser
{
    private const int MaxNesting = 64;

    public static IReadOnlyList<ContentOperation> Parse(byte[] content)
    {
        var scanner = new CoreTokenScanner(
            new MemoryInputBytes(content), false, new StackDepthGuard(MaxNesting), ScannerScope.None, null, true);
        var operations = new List<ContentOperation>();
        var operands = new List<IToken>();
        var start = 0;
        while (scanner.MoveNext())
        {
            switch (scanner.CurrentToken)
            {
                case InlineImageDataToken:
                    // The scanner reads inline image data up to and including "EI"; the whole image becomes one operation.
                    var imageEnd = ImageEnd(content, (int)scanner.CurrentPosition);
                    operations.Add(new ContentOperation("BI", [], start, imageEnd));
                    operands.Clear();
                    start = imageEnd;
                    break;
                case OperatorToken { Data: "BI" }:
                    // The image dictionary follows as operands; the operation ends with the image data.
                    break;
                case OperatorToken op:
                    // The scanner may have read the delimiter behind the operator, so the end is computed from its start.
                    var operatorEnd = (int)scanner.CurrentTokenStart + op.Data.Length;
                    operations.Add(new ContentOperation(op.Data, operands.ToArray(), start, operatorEnd));
                    operands.Clear();
                    start = operatorEnd;
                    break;
                case CommentToken:
                    break;
                default:
                    operands.Add(scanner.CurrentToken);
                    break;
            }
        }

        return operations;
    }

    /// <summary>Returns the offset just behind the "EI" that the scanner has read, whether its position stands on the "I" or behind it.</summary>
    private static int ImageEnd(byte[] content, int position)
    {
        for (var i = Math.Min(position, content.Length - 1); i > 0; i--)
        {
            if (content[i] == 'I' && content[i - 1] == 'E')
            {
                return i + 1;
            }
        }

        throw new FormatException("An inline image has no end.");
    }
}

using System.Text.RegularExpressions;
using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Builds <see cref="ValueSource"/> entries from lines, words and pattern matches.</summary>
internal static class LineSource
{
    public static ValueSource Of(string field, PageLine line) => Of(field, line.Page, line.Top, line.Line.Words);

    public static ValueSource Of(string field, int page, double top, IReadOnlyList<TextWord> words) =>
        new(field, page, words[0].Left, words[^1].Right, top, string.Join(' ', words.Select(word => word.Text)));

    public static ValueSource Of(string field, PageLine line, Group group)
    {
        // The line text is the words joined by single spaces, so character positions map back to words.
        var words = line.Line.Words;
        TextWord? first = null;
        TextWord? last = null;
        var offset = 0;
        foreach (var word in words)
        {
            var end = offset + word.Text.Length;
            if (end > group.Index && offset < group.Index + group.Length)
            {
                first ??= word;
                last = word;
            }

            offset = end + 1;
        }

        first ??= words[0];
        return new ValueSource(field, line.Page, first.Left, (last ?? first).Right, line.Top, group.Value);
    }
}

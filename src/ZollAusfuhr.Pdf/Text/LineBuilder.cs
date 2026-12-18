using System.Text;
using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Pdf.Text;

/// <summary>Turns the characters of a page into words and lines.</summary>
internal static class LineBuilder
{
    /// <summary>A horizontal gap wider than this share of the font size separates two words.</summary>
    private const double WordGapFactor = 0.15;

    /// <summary>Text that starts further left than this many points before the previous character ended is a new word.</summary>
    private const double MaxBackwardStep = 1.0;

    /// <summary>Characters whose baselines differ by more than this many points never belong to the same word.</summary>
    private const double BaselineTolerance = 0.5;

    public static IReadOnlyList<TextLine> Build(IEnumerable<Glyph> glyphs, double lineTolerance)
    {
        var lines = new List<List<TextWord>>();
        foreach (var word in BuildWords(glyphs).OrderBy(word => word.Top))
        {
            // Words are compared with the first word of the line, so a line cannot drift downwards.
            if (lines.Count > 0 && word.Top - lines[^1][0].Top <= lineTolerance)
            {
                lines[^1].Add(word);
            }
            else
            {
                lines.Add([word]);
            }
        }

        return [.. lines.Select(words => new TextLine(words[0].Top, [.. words.OrderBy(word => word.Left)]))];
    }

    /// <summary>
    /// Builds words in content stream order. Sorting characters by position first would mix up texts that
    /// overlap, for example a long item number that runs into the description column.
    /// </summary>
    private static IEnumerable<TextWord> BuildWords(IEnumerable<Glyph> glyphs)
    {
        var text = new StringBuilder();
        Glyph first = default;
        Glyph last = default;
        foreach (var glyph in glyphs)
        {
            var isSpace = string.IsNullOrWhiteSpace(glyph.Text);
            if (text.Length > 0 && (isSpace || StartsNewWord(last, glyph)))
            {
                yield return new TextWord(text.ToString(), first.Left, last.Right, first.Top, first.FontSize);
                text.Clear();
            }

            if (isSpace)
            {
                continue;
            }

            if (text.Length == 0)
            {
                first = glyph;
            }

            text.Append(glyph.Text);
            last = glyph;
        }

        if (text.Length > 0)
        {
            yield return new TextWord(text.ToString(), first.Left, last.Right, first.Top, first.FontSize);
        }
    }

    private static bool StartsNewWord(Glyph previous, Glyph next)
    {
        var gap = next.Left - previous.Right;
        return Math.Abs(next.Top - previous.Top) > BaselineTolerance
            || gap > WordGapFactor * previous.FontSize
            || gap < -MaxBackwardStep;
    }
}

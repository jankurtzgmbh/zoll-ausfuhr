using System.Text.RegularExpressions;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>The preference statement as read from an invoice.</summary>
/// <param name="Text">The lines of the statement joined by single spaces.</param>
/// <param name="IsComplete"><see langword="true"/> if the statement ended at its closing pattern or the end of a sentence; <see langword="false"/> if the reader stopped for another reason (gap, line limit, page or section end).</param>
internal sealed record PrintedStatement(string Text, bool IsComplete);

/// <summary>
/// Finds the printed preference statement. It may stand in a column next to other text, so the start pattern
/// is tried at every word of a line, and only words in that column are read. The statement ends at a line that
/// matches the closing pattern of the layout profile or, without one, at the end of a sentence (as in 1.0.3, which
/// looked for its closing words). A line that follows directly and belongs to something else is thereby not taken along.
/// </summary>
internal sealed class StatementReader(LayoutProfile profile, ProfilePatterns patterns, ExtractionLog log)
{
    private const double ColumnTolerance = 1.0;

    /// <summary>A gap of more than this many font sizes between two lines ends the statement (but then its end is unclear).</summary>
    private const double MaxLineGap = 1.8;

    /// <summary>A full stop, question or exclamation mark (possibly followed by a closing quote or bracket) that does not follow an abbreviation of up to three letters.</summary>
    private static readonly Regex SentenceEnd = new(
        @"(?<!\b\p{L}{1,3})[.!?]['""”)\]]*\s*$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));

    public PrintedStatement? Read(IReadOnlyList<PageLine> section)
    {
        if (patterns.StatementStart is not { } start)
        {
            return null;
        }

        for (var index = 0; index < section.Count; index++)
        {
            var words = section[index].Line.Words;
            for (var first = 0; first < words.Count; first++)
            {
                if (start.IsMatch(string.Join(' ', words.Skip(first).Select(word => word.Text))))
                {
                    return Collect(section, index, words[first].Left - ColumnTolerance);
                }
            }
        }

        return null;
    }

    private PrintedStatement Collect(IReadOnlyList<PageLine> section, int start, double left)
    {
        var parts = new List<string>();
        var previousTop = section[start].Top;
        var complete = false;
        for (var index = start; index < section.Count && parts.Count < profile.Statement.MaxLines; index++)
        {
            var line = section[index];
            var words = line.Line.Words.Where(word => word.Left >= left).ToList();
            if (line.Page != section[start].Page)
            {
                break;
            }

            if (words.Count == 0)
            {
                continue;
            }

            if (line.Top - previousTop > MaxLineGap * Math.Max(words[0].FontSize, 1))
            {
                break;
            }

            var source = LineSource.Of(InvoiceFieldNames.PreferenceStatement, line.Page, line.Top, words);
            parts.Add(source.Text);
            log.Add(source);
            previousTop = line.Top;
            if (Ends(source.Text))
            {
                complete = true;
                break;
            }
        }

        return new PrintedStatement(string.Join(' ', parts), complete);
    }

    private bool Ends(string lineText) =>
        patterns.StatementEnd is { } end ? end.IsMatch(lineText) : SentenceEnd.IsMatch(lineText);
}

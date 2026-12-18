using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>
/// Finds the printed preference statement. It may stand in a column next to other text, so the start pattern
/// is tried at every word of a line, and only words in that column are read.
/// </summary>
internal sealed class StatementReader(LayoutProfile profile, ProfilePatterns patterns, ExtractionLog log)
{
    private const double ColumnTolerance = 1.0;

    /// <summary>A gap of more than this many font sizes between two lines ends the statement.</summary>
    private const double MaxLineGap = 1.8;

    public string? Read(IReadOnlyList<PageLine> section)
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

    private string Collect(IReadOnlyList<PageLine> section, int start, double left)
    {
        var parts = new List<string>();
        var previousTop = section[start].Top;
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
        }

        return string.Join(' ', parts);
    }
}

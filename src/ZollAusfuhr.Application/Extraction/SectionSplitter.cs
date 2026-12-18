using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Splits a document into the parts that belong to one invoice each.</summary>
internal static class SectionSplitter
{
    public static IReadOnlyList<IReadOnlyList<PageLine>> Split(DocumentText text, ProfilePatterns patterns)
    {
        var lines = text.Pages
            .SelectMany(page => page.Lines.Select(line => new PageLine(page.Number, line)))
            .Where(line => line.Line.Words.Count > 0 && !patterns.Ignore.Any(ignore => ignore.IsMatch(line.Text)))
            .ToList();
        var starts = Enumerable.Range(0, lines.Count)
            .Where(index => patterns.InvoiceStart?.IsMatch(lines[index].Text) == true)
            .ToList();

        var begins = starts.Select((start, i) => Begin(lines, start, i == 0 ? -1 : starts[i - 1], patterns)).ToList();
        var sections = new List<IReadOnlyList<PageLine>>();
        for (var i = 0; i < begins.Count; i++)
        {
            var end = i + 1 < begins.Count ? begins[i + 1] : lines.Count;
            sections.Add(lines.GetRange(begins[i], end - begins[i]));
        }

        return sections;
    }

    /// <summary>
    /// An invoice that starts a page also owns the lines above its start (letterhead, date), unless the
    /// item table of the previous invoice continues there.
    /// </summary>
    private static int Begin(List<PageLine> lines, int start, int previousStart, ProfilePatterns patterns)
    {
        var first = start;
        while (first - 1 > previousStart && lines[first - 1].Page == lines[start].Page)
        {
            first--;
        }

        return Enumerable.Range(first, start - first).Any(index => patterns.IsItemLine(lines[index].Text)) ? start : first;
    }
}

using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Tests.Extraction;

/// <summary>Builds document text for tests: every character is 5 points wide, words are 3 points apart.</summary>
internal sealed class TextBuilder
{
    private readonly List<TextPage> _pages = [];
    private List<(double Line, TextWord Word)> _words = [];

    public TextBuilder Add(double left, double top, string text) => Add(top, left, top, text);

    /// <summary>Adds words to the line at <paramref name="lineTop"/> that stand on their own baseline, as words of another column do on a real invoice.</summary>
    public TextBuilder Add(double lineTop, double left, double top, string text)
    {
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            _words.Add((lineTop, new TextWord(word, left, left + (word.Length * 5), top, 9)));
            left += (word.Length * 5) + 3;
        }

        return this;
    }

    public TextBuilder NextPage()
    {
        var lines = _words
            .GroupBy(entry => entry.Line)
            .OrderBy(group => group.Key)
            .Select(group => new TextLine(group.Key, [.. group.Select(entry => entry.Word).OrderBy(word => word.Left)]))
            .ToList();
        _pages.Add(new TextPage(_pages.Count + 1, 595, 842, lines));
        _words = [];
        return this;
    }

    public DocumentText Build()
    {
        NextPage();
        return new DocumentText(_pages);
    }
}

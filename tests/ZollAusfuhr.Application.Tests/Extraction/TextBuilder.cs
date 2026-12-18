using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Tests.Extraction;

/// <summary>Builds document text for tests: every character is 5 points wide, words are 3 points apart.</summary>
internal sealed class TextBuilder
{
    private readonly List<TextPage> _pages = [];
    private List<TextWord> _words = [];

    public TextBuilder Add(double left, double top, string text)
    {
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            _words.Add(new TextWord(word, left, left + (word.Length * 5), top, 9));
            left += (word.Length * 5) + 3;
        }

        return this;
    }

    public TextBuilder NextPage()
    {
        var lines = _words
            .GroupBy(word => word.Top)
            .OrderBy(group => group.Key)
            .Select(group => new TextLine(group.Key, [.. group.OrderBy(word => word.Left)]))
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

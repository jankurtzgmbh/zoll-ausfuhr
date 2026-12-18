using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>A line of text together with the number of its page.</summary>
internal sealed record PageLine(int Page, TextLine Line)
{
    public string Text => Line.Text;

    public double Left => Line.Words[0].Left;

    public double Top => Line.Top;
}

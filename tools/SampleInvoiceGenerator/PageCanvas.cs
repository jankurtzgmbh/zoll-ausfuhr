namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

/// <summary>Collects the text of one page before it is written, so that the page count is known first.</summary>
internal sealed class PageCanvas
{
    private readonly List<TextRun> runs = [];

    public IReadOnlyList<TextRun> Runs => runs;

    public void Left(double x, double top, string text, double size = InvoiceLayout.TextSize)
    {
        Add(x, top, text, size, false);
    }

    public void Right(double right, double top, string text, double size = InvoiceLayout.TextSize)
    {
        Add(right, top, text, size, true);
    }

    private void Add(double x, double top, string text, double size, bool alignRight)
    {
        if (!string.IsNullOrEmpty(text))
        {
            runs.Add(new TextRun(x, top, text, size, alignRight));
        }
    }
}

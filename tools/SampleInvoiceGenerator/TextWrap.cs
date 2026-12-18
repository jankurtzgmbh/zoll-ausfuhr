namespace ZollAusfuhr.Tools.SampleInvoiceGenerator;

internal static class TextWrap
{
    /// <summary>Breaks text at spaces so that no line is longer than <paramref name="maxLength"/> characters.</summary>
    public static IReadOnlyList<string> Wrap(string text, int maxLength)
    {
        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (current.Length > 0 && current.Length + 1 + word.Length > maxLength)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = current.Length == 0 ? word : current + " " + word;
            }
        }

        if (current.Length > 0)
        {
            lines.Add(current);
        }

        return lines;
    }
}

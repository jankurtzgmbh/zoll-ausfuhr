using System.Text;
using ZollAusfuhr.Application.Ports;

namespace ZollAusfuhr.Application.Corrections;

/// <summary>Breaks a statement into lines that fit a width, measured in the font of the printed text.</summary>
internal static class StatementWrapper
{
    /// <summary>Breaks a text at spaces; a word wider than the width stands alone on its line.</summary>
    /// <param name="text">The text.</param>
    /// <param name="width">The width of a line in points.</param>
    /// <param name="fontSize">The font size.</param>
    /// <param name="measurer">Measures the text.</param>
    /// <param name="page">The page of the word whose font is used.</param>
    /// <param name="styleLeft">The left edge of that word.</param>
    /// <param name="styleBaseline">The baseline of that word.</param>
    /// <returns>The lines, without trailing spaces.</returns>
    public static IReadOnlyList<string> Wrap(string text, double width, double fontSize, ITextMeasurer measurer, int page, double styleLeft, double styleBaseline)
    {
        var lines = new List<string>();
        var current = new StringBuilder();
        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && measurer.Width(page, styleLeft, styleBaseline, candidate, fontSize) > width)
            {
                lines.Add(current.ToString());
                current.Clear();
                candidate = word;
            }

            current.Clear().Append(candidate);
        }

        if (current.Length > 0)
        {
            lines.Add(current.ToString());
        }

        return lines;
    }
}

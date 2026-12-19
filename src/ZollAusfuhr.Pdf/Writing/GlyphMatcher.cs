using ZollAusfuhr.Application.Corrections;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>
/// Finds the glyphs of a text to be removed. The place alone is not enough, because printed text may overlap
/// (a long item number running into the description). The glyphs must also follow one another in the content
/// stream and spell the text. Text printed several times over itself (simulated bold) is found every time.
/// </summary>
internal static class GlyphMatcher
{
    public static IReadOnlyList<ShownGlyph> Find(IReadOnlyList<ShownGlyph> glyphs, TextRemoval removal, double tolerance)
    {
        var wanted = WithoutWhiteSpace(removal.Text);
        var found = new List<ShownGlyph>();
        if (wanted.Length == 0)
        {
            return found;
        }

        var i = 0;
        while (i < glyphs.Count)
        {
            var end = RunEnd(glyphs, i, removal, wanted, tolerance);
            if (end > i)
            {
                found.AddRange(glyphs.Skip(i).Take(end - i));
                i = end;
            }
            else
            {
                i++;
            }
        }

        return found;
    }

    /// <summary>Returns the end of a run of glyphs from <paramref name="start"/> that spells the text inside the place, or <paramref name="start"/> if there is none.</summary>
    private static int RunEnd(IReadOnlyList<ShownGlyph> glyphs, int start, TextRemoval removal, string wanted, double tolerance)
    {
        var spelled = 0;
        for (var j = start; j < glyphs.Count && Inside(glyphs[j], removal, tolerance); j++)
        {
            var text = WithoutWhiteSpace(glyphs[j].Text);
            if (spelled == 0 && text.Length == 0)
            {
                return start;
            }

            if (!wanted.AsSpan(spelled).StartsWith(text, StringComparison.Ordinal))
            {
                return start;
            }

            spelled += text.Length;
            if (spelled == wanted.Length)
            {
                return j + 1;
            }
        }

        return start;
    }

    private static bool Inside(ShownGlyph glyph, TextRemoval removal, double tolerance) =>
        glyph.Center >= removal.Left - tolerance && glyph.Center <= removal.Right + tolerance
        && Math.Abs(glyph.Baseline - removal.Baseline) <= tolerance;

    private static string WithoutWhiteSpace(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
}

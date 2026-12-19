using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Corrections;

/// <summary>
/// Compares the text of a corrected invoice, read again, with the text of the original and with the plan: the new text
/// stands where it was planned, the removed text is gone, and every line the plan does not touch reads as before.
/// It works on <see cref="DocumentText"/> only, so it does not depend on how the PDF is written.
/// </summary>
public static class CorrectionOutcomeCheck
{
    private const double SameLine = 1.0;
    private const double SamePlace = 0.5;

    /// <summary>The reader merges words within 3 pt into one line, so lines this near to a change may read differently.</summary>
    private const double TouchedBand = 3.5;

    /// <summary>Checks a corrected document.</summary>
    /// <param name="plan">The plan that was carried out.</param>
    /// <param name="original">The text of the original file.</param>
    /// <param name="corrected">The text of the corrected file.</param>
    /// <returns>What does not fit, one sentence each; empty if the corrected file reads as planned.</returns>
    public static IReadOnlyList<string> Check(CorrectionPlan plan, DocumentText original, DocumentText corrected)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(corrected);
        var findings = new List<string>();
        if (original.Pages.Count != corrected.Pages.Count)
        {
            findings.Add($"The file has {corrected.Pages.Count} pages, the original {original.Pages.Count}.");
            return findings;
        }

        var removals = plan.Steps.SelectMany(step => step.Removals).ToList();
        var insertions = plan.Steps.SelectMany(step => step.Insertions).ToList();
        foreach (var insertion in insertions)
        {
            CheckInsertion(insertion, corrected, findings);
        }

        foreach (var removal in removals)
        {
            CheckRemoval(removal, insertions, corrected, findings);
        }

        for (var i = 0; i < original.Pages.Count; i++)
        {
            var number = original.Pages[i].Number;
            var touched = removals.Where(removal => removal.Page == number).Select(removal => removal.Baseline)
                .Concat(insertions.Where(insertion => insertion.Page == number).Select(insertion => insertion.Baseline))
                .ToList();
            CheckUntouched(original.Pages[i], corrected.Pages[i], touched, findings);
        }

        return findings;
    }

    private static void CheckInsertion(TextInsertion insertion, DocumentText corrected, List<string> findings)
    {
        var page = corrected.Pages.FirstOrDefault(candidate => candidate.Number == insertion.Page);
        var wanted = WithoutSpace(insertion.Text);
        var found = page is null
            ? string.Empty
            : string.Concat(WordsOnLine(page, insertion.Baseline).Where(word => word.Left >= insertion.Left - SamePlace).OrderBy(word => word.Left).Select(word => word.Text));
        if (!found.StartsWith(wanted, StringComparison.Ordinal))
        {
            findings.Add($"Page {insertion.Page}: the new text \"{insertion.Text}\" is not read at its place.");
        }
    }

    private static void CheckRemoval(TextRemoval removal, List<TextInsertion> insertions, DocumentText corrected, List<string> findings)
    {
        var page = corrected.Pages.FirstOrDefault(candidate => candidate.Number == removal.Page);
        if (page is null)
        {
            return;
        }

        var rewritten = insertions.Any(insertion =>
            insertion.Page == removal.Page
            && Math.Abs(insertion.Baseline - removal.Baseline) < SameLine
            && Math.Abs(insertion.Left - removal.Left) < SamePlace
            && WithoutSpace(insertion.Text).StartsWith(WithoutSpace(removal.Text), StringComparison.Ordinal));
        var remaining = string.Concat(
            WordsOnLine(page, removal.Baseline)
                .Where(word => word.Left >= removal.Left - SamePlace && word.Right <= removal.Right + SamePlace)
                .OrderBy(word => word.Left)
                .Select(word => word.Text));
        if (!rewritten && remaining.Contains(WithoutSpace(removal.Text), StringComparison.Ordinal))
        {
            findings.Add($"Page {removal.Page}: the removed text \"{removal.Text}\" is still read at its place.");
        }
    }

    private static void CheckUntouched(TextPage original, TextPage corrected, List<double> touched, List<string> findings)
    {
        var untouchedBefore = original.Lines.Where(line => !IsTouched(line.Top, touched)).ToList();
        var untouchedAfter = corrected.Lines.Where(line => !IsTouched(line.Top, touched)).ToList();
        foreach (var line in untouchedBefore.Where(line => !untouchedAfter.Any(other => Same(line, other))))
        {
            findings.Add($"Page {original.Number}: the line \"{line.Text}\" is no longer read as before.");
        }

        foreach (var line in untouchedAfter.Where(line => !untouchedBefore.Any(other => Same(line, other))))
        {
            findings.Add($"Page {original.Number}: the line \"{line.Text}\" is new although no change was planned there.");
        }
    }

    private static bool Same(TextLine first, TextLine second) =>
        Math.Abs(first.Top - second.Top) < SamePlace && string.Equals(first.Text, second.Text, StringComparison.Ordinal);

    private static bool IsTouched(double top, List<double> touched) => touched.Exists(baseline => Math.Abs(baseline - top) <= TouchedBand);

    private static IEnumerable<TextWord> WordsOnLine(TextPage page, double baseline) =>
        page.Lines.Where(line => Math.Abs(line.Top - baseline) < TouchedBand)
            .SelectMany(line => line.Words)
            .Where(word => Math.Abs(word.Top - baseline) < SameLine);

    private static string WithoutSpace(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));
}

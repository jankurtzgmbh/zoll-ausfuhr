using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Corrections;

/// <summary>
/// Compares the text of a corrected invoice, read again, with the text of the original and with the plan: the new text
/// stands where it was planned, the removed text is gone, and every word the plan does not touch reads as before.
/// It works on <see cref="DocumentText"/> only, so it does not depend on how the PDF is written.
/// </summary>
public static class CorrectionOutcomeCheck
{
    private const double SameLine = 1.0;
    private const double SamePlace = 0.5;

    /// <summary>The reader merges words within 3 pt into one line, so lines this near to a change are compared word by word.</summary>
    private const double TouchedBand = 3.5;

    /// <summary>A word this near to a changed place may merge with the new text or lose a neighbour; it is not compared.</summary>
    private const double MergeGap = 3.0;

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

        // The words of the corrected file that are new text, and the places that changed, per page.
        var inserted = new HashSet<TextWord>(ReferenceEqualityComparer.Instance);
        var changed = new List<Region>();
        foreach (var insertion in insertions)
        {
            CheckInsertion(insertion, corrected, inserted, changed, findings);
        }

        foreach (var removal in removals)
        {
            changed.Add(new Region(removal.Page, removal.Baseline, removal.Left, removal.Right));
            CheckRemoval(removal, corrected, inserted, findings);
        }

        for (var i = 0; i < original.Pages.Count; i++)
        {
            var number = original.Pages[i].Number;
            var regions = changed.Where(region => region.Page == number).ToList();
            CheckUntouched(original.Pages[i], corrected.Pages[i], regions, findings);
            CheckNearChanges(original.Pages[i], corrected.Pages[i], regions, inserted, findings);
        }

        return findings;
    }

    /// <summary>The new text must be read from a word that starts at the planned left edge, on its baseline.</summary>
    private static void CheckInsertion(TextInsertion insertion, DocumentText corrected, HashSet<TextWord> inserted, List<Region> changed, List<string> findings)
    {
        var wanted = WithoutSpace(insertion.Text);
        if (wanted.Length == 0)
        {
            return;
        }

        var page = corrected.Pages.FirstOrDefault(candidate => candidate.Number == insertion.Page);
        var words = page is null ? [] : WordsOnLine(page, insertion.Baseline).OrderBy(word => word.Left).ToList();
        var start = words.FindIndex(word => Math.Abs(word.Left - insertion.Left) < SamePlace);
        var used = new List<TextWord>();
        var found = string.Empty;
        for (var i = start; i >= 0 && i < words.Count && found.Length < wanted.Length; i++)
        {
            found += words[i].Text;
            used.Add(words[i]);
        }

        if (!found.StartsWith(wanted, StringComparison.Ordinal))
        {
            findings.Add($"Page {insertion.Page}: the new text \"{insertion.Text}\" is not read at its place.");
            changed.Add(new Region(insertion.Page, insertion.Baseline, insertion.Left, insertion.Left));
            return;
        }

        inserted.UnionWith(used);
        changed.Add(new Region(insertion.Page, insertion.Baseline, insertion.Left, used.Max(word => word.Right)));
    }

    /// <summary>No part of the removed text may still be read inside its place, unless it is part of a new text written there.</summary>
    private static void CheckRemoval(TextRemoval removal, DocumentText corrected, HashSet<TextWord> inserted, List<string> findings)
    {
        var page = corrected.Pages.FirstOrDefault(candidate => candidate.Number == removal.Page);
        if (page is null)
        {
            return;
        }

        var removed = WithoutSpace(removal.Text);
        var left = WordsOnLine(page, removal.Baseline)
            .Where(word => word.Left >= removal.Left - SamePlace && word.Right <= removal.Right + SamePlace)
            .Where(word => !inserted.Contains(word) && removed.Contains(WithoutSpace(word.Text), StringComparison.Ordinal))
            .ToList();
        if (left.Count > 0)
        {
            findings.Add($"Page {removal.Page}: the removed text \"{removal.Text}\" is still read at its place (\"{string.Join(' ', left.Select(word => word.Text))}\").");
        }
    }

    /// <summary>Every line away from the changes reads as in the original, and no new line appears.</summary>
    private static void CheckUntouched(TextPage original, TextPage corrected, List<Region> regions, List<string> findings)
    {
        var untouchedBefore = original.Lines.Where(line => !IsTouched(line.Top, regions)).ToList();
        var untouchedAfter = corrected.Lines.Where(line => !IsTouched(line.Top, regions)).ToList();
        foreach (var line in untouchedBefore.Where(line => !untouchedAfter.Any(other => Same(line, other))))
        {
            findings.Add($"Page {original.Number}: the line \"{line.Text}\" is no longer read as before.");
        }

        foreach (var line in untouchedAfter.Where(line => !untouchedBefore.Any(other => Same(line, other))))
        {
            findings.Add($"Page {original.Number}: the line \"{line.Text}\" is new although no change was planned there.");
        }
    }

    /// <summary>
    /// On lines near a change the reader may group words into lines differently, so they are compared word by word: every word
    /// that is not at a changed place (or right next to one) is read before and after at the same place.
    /// </summary>
    private static void CheckNearChanges(TextPage original, TextPage corrected, List<Region> regions, HashSet<TextWord> inserted, List<string> findings)
    {
        var before = original.Lines.Where(line => IsTouched(line.Top, regions)).SelectMany(line => line.Words).Where(word => !IsNear(word, regions)).ToList();
        var after = corrected.Lines.Where(line => IsTouched(line.Top, regions)).SelectMany(line => line.Words)
            .Where(word => !inserted.Contains(word) && !IsNear(word, regions)).ToList();
        foreach (var word in before.Where(word => !after.Any(other => Same(word, other))))
        {
            findings.Add($"Page {original.Number}: the word \"{word.Text}\" near a change is no longer read as before.");
        }

        foreach (var word in after.Where(word => !before.Any(other => Same(word, other))))
        {
            findings.Add($"Page {original.Number}: the word \"{word.Text}\" near a change is new although no change was planned there.");
        }
    }

    private static bool Same(TextLine first, TextLine second) =>
        Math.Abs(first.Top - second.Top) < SamePlace && string.Equals(first.Text, second.Text, StringComparison.Ordinal);

    private static bool Same(TextWord first, TextWord second) =>
        Math.Abs(first.Top - second.Top) < SamePlace && Math.Abs(first.Left - second.Left) < SamePlace
        && string.Equals(first.Text, second.Text, StringComparison.Ordinal);

    private static bool IsTouched(double top, List<Region> regions) => regions.Exists(region => Math.Abs(region.Baseline - top) <= TouchedBand);

    private static bool IsNear(TextWord word, List<Region> regions) => regions.Exists(region =>
        Math.Abs(word.Top - region.Baseline) < SameLine && word.Right > region.Left - MergeGap && word.Left < region.Right + MergeGap);

    private static IEnumerable<TextWord> WordsOnLine(TextPage page, double baseline) =>
        page.Lines.Where(line => Math.Abs(line.Top - baseline) < TouchedBand)
            .SelectMany(line => line.Words)
            .Where(word => Math.Abs(word.Top - baseline) < SameLine);

    private static string WithoutSpace(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));

    /// <summary>A place that the plan changes: a removed text or the words of a new text.</summary>
    private sealed record Region(int Page, double Baseline, double Left, double Right);
}

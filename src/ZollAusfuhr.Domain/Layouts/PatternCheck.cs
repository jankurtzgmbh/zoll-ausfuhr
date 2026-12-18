using System.Text.RegularExpressions;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Layouts;

/// <summary>Checks the regular expressions of a layout profile (threat T5: patterns that never finish).</summary>
internal static class PatternCheck
{
    /// <summary>The longest pattern a profile may contain.</summary>
    public const int MaxLength = 1000;

    /// <summary>The time limit for every pattern match, also used by the extraction engine.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(250);

    /// <summary>Lines that make badly built patterns (nested repetition) take very long.</summary>
    private static readonly string[] ProbeLines =
    [
        new string('a', 40) + "!",
        new string('1', 40) + "!",
        new string(' ', 40) + "!",
        string.Concat(Enumerable.Repeat("1.234,56 ", 12)) + "!",
        string.Concat(Enumerable.Repeat("ab 12 ", 12)) + "!",
    ];

    public static void Validate(
        string pattern, string field, bool required, IReadOnlyList<string> groups, ICollection<ValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            if (required)
            {
                issues.Add(LayoutIssues.PatternMissing.For(field));
            }

            return;
        }

        if (pattern.Length > MaxLength)
        {
            issues.Add(LayoutIssues.PatternTooLong.For(field, MaxLength));
            return;
        }

        Regex regex;
        try
        {
            regex = new Regex(pattern, RegexOptions.CultureInvariant, Timeout);
        }
        catch (ArgumentException)
        {
            issues.Add(LayoutIssues.PatternInvalid.For(field));
            return;
        }

        var known = regex.GetGroupNames();
        foreach (var group in groups.Where(group => !known.Contains(group, StringComparer.Ordinal)))
        {
            issues.Add(LayoutIssues.PatternGroupMissing.For(field, group));
        }

        if (IsSlow(regex))
        {
            issues.Add(LayoutIssues.PatternTooSlow.For(field));
        }
    }

    private static bool IsSlow(Regex regex)
    {
        try
        {
            foreach (var line in ProbeLines)
            {
                regex.IsMatch(line);
            }

            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            return true;
        }
    }
}

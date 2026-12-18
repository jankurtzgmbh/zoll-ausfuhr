using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Extraction;

/// <summary>Decides whether a document has the layout of a profile.</summary>
public static class LayoutFingerprint
{
    /// <summary>Checks whether every fingerprint text of the profile occurs in the document.</summary>
    /// <param name="text">The text of the document.</param>
    /// <param name="profile">The layout profile.</param>
    /// <returns><see langword="true"/> if all texts occur; <see langword="false"/> for a profile without fingerprint.</returns>
    public static bool Matches(DocumentText text, LayoutProfile profile)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(profile);
        var lines = text.Pages.SelectMany(page => page.Lines).Select(line => line.Text).ToList();
        return profile.Fingerprint.Count > 0
            && profile.Fingerprint.All(mark => lines.Exists(line => line.Contains(mark, StringComparison.Ordinal)));
    }
}

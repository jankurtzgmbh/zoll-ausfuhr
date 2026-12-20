using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop.Presentation.Corrections;

/// <summary>One change of the corrected invoice, as a row of the list below the two pages.</summary>
/// <param name="Id">The number of the change; the marks on the pages carry it in their field name (see <see cref="CorrectionPreview.FieldOf"/>).</param>
/// <param name="What">What is changed, e.g. „Gesamt-Rohmasse ersetzt“.</param>
/// <param name="Page">The page the change is on, starting at 1.</param>
/// <param name="Before">The printed text that goes; empty if text is only added.</param>
/// <param name="After">The new text; empty if text is only removed.</param>
public sealed record ChangeRow(int Id, string What, int Page, string Before, string After);

/// <summary>What the preview of the corrected invoice shows. The form only lays it out; the corrected file is not on disk until the form writes it for the viewer.</summary>
public sealed record CorrectionPreview
{
    /// <summary>Gets the corrected file; <see langword="null"/> if there is none (<see cref="Problem"/> says why).</summary>
    public byte[]? Content { get; init; }

    /// <summary>Gets why no corrected file can be shown, in German, or <see langword="null"/> if there is one.</summary>
    public string? Problem { get; init; }

    /// <summary>Gets a note above the pages: the invoice needs no correction, or the fonts of the new text. Empty if there is none.</summary>
    public string Note { get; init; } = string.Empty;

    /// <summary>Gets the changes, in the order of the page.</summary>
    public IReadOnlyList<ChangeRow> Rows { get; init; } = [];

    /// <summary>Gets the places of the removed text on the original.</summary>
    public IReadOnlyList<SourceMark> OriginalMarks { get; init; } = [];

    /// <summary>Gets the places of the new text on the corrected file.</summary>
    public IReadOnlyList<SourceMark> CorrectedMarks { get; init; } = [];

    /// <summary>Gets the size of every page as the reading saw it; the marks are relative to it. The pages of both files have the same size.</summary>
    public IReadOnlyList<PageSize> Pages { get; init; } = [];

    /// <summary>Gets the name of the field of the marks of a change.</summary>
    /// <param name="id">The number of the change.</param>
    public static string FieldOf(int id) => "change[" + id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]";
}

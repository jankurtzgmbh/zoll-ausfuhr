using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Messages;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Resources;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Desktop.Presentation.Corrections;

/// <summary>
/// Makes the preview with <see cref="DeclarationExportService.PreviewCorrectionAsync"/>, the code that makes the corrected file for the export,
/// so that the preview shows the file the export writes for the same entries. Warnings do not stop the preview: the export asks for them.
/// </summary>
public sealed class InvoiceCorrectionPreviewer(DeclarationExportService service, MessageCatalog messages) : ICorrectionPreviewer
{
    // Upper edge above the baseline and lower edge below it, in font sizes (as the marks of the check).
    private const double Ascent = 0.95;
    private const double Descent = 0.3;
    private const double MarkPadding = 0.15;

    /// <inheritdoc/>
    public async Task<CorrectionPreview> PreviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tenantId);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(manual);
        var id = TenantId.TryCreate(tenantId);
        if (!id.IsSuccess)
        {
            return new CorrectionPreview { Problem = messages.Format(id.Error!) };
        }

        // The same date as the export: it fixes the exchange rate, and the value in euros decides on the preference statement.
        var input = manual.ToExportInput() with { AcceptWarnings = true, PresentationDate = presentationDate };
        var result = await Task.Run(() => service.PreviewCorrectionAsync(id.Value, path, input, cancellationToken), cancellationToken).ConfigureAwait(false);
        return result.IsSuccess ? From(result.Value) : new CorrectionPreview { Problem = messages.Format(result.Error!) };
    }

    /// <summary>Turns the outcome into what the form shows.</summary>
    /// <param name="outcome">The outcome of the preview.</param>
    public static CorrectionPreview From(CorrectionPreviewOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.Made)
        {
            var errors = outcome.Check.Check.Issues.Concat(outcome.Issues).Count(issue => issue.Severity == Severity.Error);
            return new CorrectionPreview { Problem = DesktopText.Format("Preview_NotReady", Math.Max(errors, 1)) };
        }

        var pages = outcome.Check.Read.Text?.Pages.Select(page => new PageSize(page.Width, page.Height)).ToList() ?? [];
        var rows = new List<ChangeRow>();
        var original = new List<SourceMark>();
        var corrected = new List<SourceMark>();
        foreach (var step in outcome.Changes.GroupBy(change => change.Step).OrderBy(group => group.Key))
        {
            var removed = step.Where(change => !change.IsInsertion).ToList();
            var inserted = step.Where(change => change.IsInsertion).ToList();
            var first = step.First();
            var label = KindText(first.Kind);
            var rowId = rows.Count;
            rows.Add(new ChangeRow(
                rowId,
                label,
                step.Min(change => change.Page),
                string.Join(" ", removed.Select(change => change.Text)),
                string.Join(" ", inserted.Select(change => change.Text))));
            original.AddRange(removed.Select(change => Mark(rowId, label, change)));
            corrected.AddRange(inserted.Select(change => Mark(rowId, label, change)));
        }

        var note = rows.Count == 0
            ? DesktopText.Get("Preview_NoCorrection")
            : outcome.EmbeddedFonts.Count == 0 ? string.Empty : DesktopText.Format("Preview_Fonts", string.Join("; ", outcome.EmbeddedFonts));
        var warning = outcome.WarningsUnconfirmed ? DesktopText.Get("Preview_WarningsOpen") : string.Empty;
        return new CorrectionPreview
        {
            Content = outcome.Content,
            Note = string.Join(" ", new[] { note, warning }.Where(text => text.Length > 0)),
            Rows = rows,
            OriginalMarks = original,
            CorrectedMarks = corrected,
            Pages = pages,
        };
    }

    /// <summary>Gets the German name of a correction.</summary>
    /// <param name="kind">The kind of the correction.</param>
    public static string KindText(CorrectionKind kind) => DesktopText.Get("Preview_Kind_" + kind.ToString());

    private static SourceMark Mark(int id, string label, CorrectionChange change)
    {
        var size = change.FontSize > 0 ? change.FontSize : 9;
        return new SourceMark(
            CorrectionPreview.FieldOf(id),
            label,
            change.Text,
            change.Page,
            change.Left - (MarkPadding * size),
            change.Baseline - (Ascent * size),
            change.Right + (MarkPadding * size),
            change.Baseline + (Descent * size));
    }
}

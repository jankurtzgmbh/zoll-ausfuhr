using ZollAusfuhr.Desktop.Presentation.Details;
using ZollAusfuhr.Desktop.Presentation.Entries;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>Where the export dialog stands.</summary>
public enum ExportPhase
{
    /// <summary>The review is being made.</summary>
    Loading = 0,

    /// <summary>The review is shown; the user decides.</summary>
    Review = 1,

    /// <summary>The files are being written.</summary>
    Running = 2,

    /// <summary>The export is over; the result is shown.</summary>
    Done = 3,
}

/// <summary>
/// The logic of the export dialog (plan 3.3): the review of the export, one box „gesehen, trotzdem exportieren“ per warning instead of one
/// common „Ja“, the release, and the result. It decides when the main button is active; the form only shows it.
/// </summary>
public sealed class ExportDialogPresenter(IDocumentExporter exporter, string tenantId, string path, ManualInput manual, DateOnly? presentationDate)
{
    private readonly HashSet<int> accepted = [];
    private bool released;

    /// <summary>Gets where the dialog stands.</summary>
    public ExportPhase Phase { get; private set; } = ExportPhase.Loading;

    /// <summary>Gets the review; <see langword="null"/> until it is made.</summary>
    public ExportReviewView? Review { get; private set; }

    /// <summary>Gets the result; <see langword="null"/> until the export is over.</summary>
    public ExportResultView? Result { get; private set; }

    /// <summary>Gets the warnings of the review, each with its own box.</summary>
    public IReadOnlyList<ExportFinding> Warnings => Review?.Findings.Where(finding => finding.Level == FindingLevel.Warning).ToList() ?? [];

    /// <summary>Gets a value indicating whether the box of a warning is ticked.</summary>
    /// <param name="findingId">The <see cref="ExportFinding.Id"/>.</param>
    public bool IsAccepted(int findingId) => accepted.Contains(findingId);

    /// <summary>Ticks or clears the box of a warning. Anything but a warning of the review is ignored.</summary>
    /// <param name="findingId">The <see cref="ExportFinding.Id"/>.</param>
    /// <param name="value">Whether the user has seen the warning and exports anyway.</param>
    public void SetAccepted(int findingId, bool value)
    {
        if (Phase != ExportPhase.Review || !Warnings.Any(finding => finding.Id == findingId))
        {
            return;
        }

        _ = value ? accepted.Add(findingId) : accepted.Remove(findingId);
    }

    /// <summary>Gets a value indicating whether the main button „Export freigeben“ is active: no error, and every warning ticked.</summary>
    public bool CanRelease => Phase == ExportPhase.Review && Review is { IsBlocked: false } && Warnings.All(finding => accepted.Contains(finding.Id));

    /// <summary>Gets the line under the findings that says why the button is not active; empty if it is.</summary>
    public string Hint => Phase != ExportPhase.Review || Review is null
        ? string.Empty
        : Review.IsBlocked
            ? DesktopText.Get("Export_ErrorsBlock")
            : CanRelease ? string.Empty : DesktopText.Get("Export_TickWarnings");

    /// <summary>Makes the review. A problem of the review ends in <see cref="Review"/> with its <see cref="ExportReviewView.Problem"/>.</summary>
    /// <param name="cancellationToken">Cancels the review.</param>
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        Phase = ExportPhase.Loading;
        Review = await exporter.ReviewAsync(tenantId, path, manual, presentationDate, cancellationToken).ConfigureAwait(true);
        Phase = ExportPhase.Review;
    }

    /// <summary>
    /// Releases the export with the warnings the user ticked. Only the first call does anything: a second click while the files are
    /// written, or after they are, never writes them again.
    /// </summary>
    /// <param name="cancellationToken">Cancels the export before anything is written.</param>
    /// <returns>The result, or <see langword="null"/> if the export cannot be released now.</returns>
    public async Task<ExportResultView?> ReleaseAsync(CancellationToken cancellationToken)
    {
        if (!CanRelease || released)
        {
            return null;
        }

        released = true;
        Phase = ExportPhase.Running;
        try
        {
            Result = await exporter.ExportAsync(tenantId, path, manual, presentationDate, warningsAccepted: Warnings.Count > 0, cancellationToken).ConfigureAwait(true);
        }
        finally
        {
            Phase = ExportPhase.Done;
        }

        return Result;
    }
}

using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Export;

/// <summary>Reviews and releases the export of one document with the same code as <c>declaration export</c>.</summary>
public interface IDocumentExporter
{
    /// <summary>Finds out what the export would do; nothing is written.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="path">The path of the PDF.</param>
    /// <param name="manual">What the user gave by hand for this document.</param>
    /// <param name="presentationDate">The date chosen by hand; <see langword="null"/> follows the proposal at the time of the export.</param>
    /// <param name="cancellationToken">Cancels the review.</param>
    Task<ExportReviewView> ReviewAsync(string tenantId, string path, ManualInput manual, DateOnly? presentationDate, CancellationToken cancellationToken);

    /// <summary>Writes the files of the export.</summary>
    /// <param name="tenantId">The code of the tenant.</param>
    /// <param name="path">The path of the PDF.</param>
    /// <param name="manual">What the user gave by hand for this document.</param>
    /// <param name="presentationDate">The date chosen by hand; <see langword="null"/> follows the proposal.</param>
    /// <param name="warningsAccepted">The user accepted every warning of the review on purpose.</param>
    /// <param name="cancellationToken">Cancels the export before anything is written.</param>
    Task<ExportResultView> ExportAsync(
        string tenantId, string path, ManualInput manual, DateOnly? presentationDate, bool warningsAccepted, CancellationToken cancellationToken);
}

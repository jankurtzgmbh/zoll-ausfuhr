using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Corrections;

/// <summary>Makes the corrected invoice of a document the way the export would, without writing, logging or remembering anything.</summary>
public interface ICorrectionPreviewer
{
    /// <summary>Makes the preview.</summary>
    /// <param name="tenantId">The code of the tenant whose rules apply.</param>
    /// <param name="path">The path of the PDF.</param>
    /// <param name="manual">What the user gave by hand for this document.</param>
    /// <param name="cancellationToken">Cancels the preview.</param>
    /// <exception cref="OperationCanceledException">The preview was cancelled.</exception>
    Task<CorrectionPreview> PreviewAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken);
}

using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>Reads and checks one PDF for the tenant. The list calls it one document after the other.</summary>
public interface IDocumentChecker
{
    /// <summary>Reads and checks a document.</summary>
    /// <param name="tenantId">The code of the tenant whose rules apply.</param>
    /// <param name="path">The path of the PDF.</param>
    /// <param name="manual">What the user gave by hand for this document; the check takes it into account.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <exception cref="OperationCanceledException">The check was cancelled.</exception>
    Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken);
}

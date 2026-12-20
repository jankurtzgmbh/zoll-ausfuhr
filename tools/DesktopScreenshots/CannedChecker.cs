using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>Answers a check from a table by file name, with invented results; a check can be held back to show the progress.</summary>
internal sealed class CannedChecker(IReadOnlyDictionary<string, DocumentCheck> answers, TaskCompletionSource? hold = null) : IDocumentChecker
{
    public async Task<DocumentCheck> CheckAsync(string tenantId, string path, ManualInput manual, CancellationToken cancellationToken)
    {
        if (hold is not null)
        {
            await hold.Task.WaitAsync(cancellationToken);
        }

        return answers[path[(path.LastIndexOf('\\') + 1)..]];
    }
}

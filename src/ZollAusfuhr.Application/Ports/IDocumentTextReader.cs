using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Reads the text of an invoice document together with the position of every word.</summary>
public interface IDocumentTextReader
{
    /// <summary>Reads a document file.</summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The text, or an error (not found, too large, protected, damaged, …). Never throws for a bad file.</returns>
    Task<Result<DocumentText>> ReadAsync(string path, CancellationToken cancellationToken);
}

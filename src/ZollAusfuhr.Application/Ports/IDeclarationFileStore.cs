using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Ports;

/// <summary>Stores declaration files in the output folder of a tenant.</summary>
public interface IDeclarationFileStore
{
    /// <summary>
    /// Writes a new file: first into a temporary file, then moved to its name. An existing file is never replaced, and the
    /// result must stay inside <paramref name="folder"/> (threat T2).
    /// </summary>
    /// <param name="folder">The output folder; it is created if needed.</param>
    /// <param name="fileName">The file name without a folder.</param>
    /// <param name="content">The content.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The full path of the file, or an error.</returns>
    Task<Result<string>> SaveNewAsync(string folder, string fileName, byte[] content, CancellationToken cancellationToken);

    /// <summary>Removes a file written by <see cref="SaveNewAsync"/>; used to undo a partly written export.</summary>
    /// <param name="path">The full path returned by <see cref="SaveNewAsync"/>.</param>
    void Remove(string path);
}

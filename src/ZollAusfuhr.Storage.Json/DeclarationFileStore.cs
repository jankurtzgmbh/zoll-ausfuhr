using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Storage.Json;

/// <summary>Writes declaration files into the output folder: temporary file first, then moved; never replaces a file.</summary>
/// <param name="documentsFolder">The documents folder of the user (<c>%DOCUMENTS%</c>).</param>
public sealed class DeclarationFileStore(string documentsFolder) : IDeclarationFileStore
{
    /// <inheritdoc/>
    public async Task<Result<string>> SaveNewAsync(string folderPattern, string tenantId, string fileName, byte[] content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(folderPattern);
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);

        var folder = folderPattern
            .Replace("%DOCUMENTS%", documentsFolder, StringComparison.OrdinalIgnoreCase)
            .Replace("%TENANT%", tenantId, StringComparison.OrdinalIgnoreCase);

        // A relative folder would depend on the working folder of the process.
        if (string.IsNullOrWhiteSpace(folderPattern) || !Path.IsPathFullyQualified(folder))
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.FolderInvalid, folderPattern);
        }

        var root = Path.GetFullPath(folder);
        var target = Path.GetFullPath(Path.Combine(root, fileName));

        // Threat T2: the name comes from document content; the result must be a plain file directly inside the folder.
        var inside = string.Equals(Path.GetDirectoryName(target), root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
            && !fileName.Contains("..", StringComparison.Ordinal);
        if (!inside)
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.OutsideFolder, fileName);
        }

        string? temp = null;
        try
        {
            Directory.CreateDirectory(root);
            if (File.Exists(target))
            {
                return OperationError.Create(ErrorKind.Conflict, ExportMessageKeys.FileExists, fileName);
            }

            temp = Path.Combine(root, $".{Guid.NewGuid():N}.tmp");
            await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
            {
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            // Without overwrite: a file that appeared in the meantime is not replaced.
            File.Move(temp, target);
            temp = null;
            return target;
        }
        catch (IOException exception)
        {
            return new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.WriteFailed, [folder]) { Detail = exception.Message };
        }
        catch (UnauthorizedAccessException exception)
        {
            return new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.WriteFailed, [folder]) { Detail = exception.Message };
        }
        finally
        {
            if (temp is not null)
            {
                TryDelete(temp);
            }
        }
    }

    /// <inheritdoc/>
    public void Remove(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryDelete(path);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A leftover file is harmless; it must not hide the original error.
        }
    }
}

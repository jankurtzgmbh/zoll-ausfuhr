using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Storage.Json;

/// <summary>Writes declaration files into the output folder: temporary file first, then moved; never replaces a file.</summary>
/// <param name="documentsFolder">The documents folder of the user (<c>%DOCUMENTS%</c>).</param>
public sealed class DeclarationFileStore(string documentsFolder) : IDeclarationFileStore
{
    private const int MaxNameNumber = 1000;

    /// <inheritdoc/>
    public async Task<Result<string>> SaveNewAsync(string folderPattern, string tenantId, string fileName, byte[] content, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(folderPattern);
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(content);
        var saved = await SaveAllNewAsync([new NewFile(folderPattern, tenantId, fileName, content)], cancellationToken).ConfigureAwait(false);
        return saved.IsSuccess ? saved.Value[0] : saved.Error!;
    }

    /// <inheritdoc/>
    public async Task<Result<IReadOnlyList<string>>> SaveAllNewAsync(IReadOnlyList<NewFile> files, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(files);
        var targets = new List<(string Folder, string Root, string Target, byte[] Content)>();
        foreach (var file in files)
        {
            var resolved = Resolve(file);
            if (!resolved.IsSuccess)
            {
                return resolved.Error!;
            }

            var (folder, root, target) = resolved.Value;
            if (file.MakeNameUnique)
            {
                target = FreeName(target, targets.Select(known => known.Target));
            }

            // Two files of one batch must not meet at the same name: the second would silently be the first.
            if (targets.Any(known => string.Equals(known.Target, target, StringComparison.OrdinalIgnoreCase)))
            {
                return OperationError.Create(ErrorKind.Conflict, ExportMessageKeys.FileExists, file.FileName);
            }

            targets.Add((folder, root, target, file.Content));
        }

        var temps = new List<string>();
        var moved = new List<string>();
        try
        {
            foreach (var (_, root, target, content) in targets)
            {
                Directory.CreateDirectory(root);
                if (File.Exists(target))
                {
                    return OperationError.Create(ErrorKind.Conflict, ExportMessageKeys.FileExists, Path.GetFileName(target));
                }

                var temp = Path.Combine(root, $".{Guid.NewGuid():N}.tmp");
                temps.Add(temp);
                await using var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous);
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            // Every file is complete on disk; now the names. Without overwrite: a file that appeared in the meantime is not replaced.
            for (var index = 0; index < targets.Count; index++)
            {
                File.Move(temps[index], targets[index].Target);
                moved.Add(targets[index].Target);
            }

            temps.Clear();
            return moved;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            moved.ForEach(TryDelete);
            moved.Clear();
            var folder = targets.Count > 0 ? targets[0].Folder : string.Empty;
            return new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.WriteFailed, [folder]) { Detail = exception.Message };
        }
        catch (OperationCanceledException)
        {
            moved.ForEach(TryDelete);
            throw;
        }
        finally
        {
            temps.ForEach(TryDelete);
        }
    }

    // A corrected invoice that was exported before is kept: the new one gets the next free number behind its name.
    private static string FreeName(string target, IEnumerable<string> taken)
    {
        var candidate = target;
        for (var number = 2; (File.Exists(candidate) || taken.Contains(candidate, StringComparer.OrdinalIgnoreCase)) && number < MaxNameNumber; number++)
        {
            candidate = Path.Combine(Path.GetDirectoryName(target)!, $"{Path.GetFileNameWithoutExtension(target)}_{number}{Path.GetExtension(target)}");
        }

        return candidate;
    }

    private Result<(string Folder, string Root, string Target)> Resolve(NewFile file)
    {
        var folder = file.FolderPattern
            .Replace("%DOCUMENTS%", documentsFolder, StringComparison.OrdinalIgnoreCase)
            .Replace("%TENANT%", file.TenantId, StringComparison.OrdinalIgnoreCase);

        // A relative folder would depend on the working folder of the process.
        if (string.IsNullOrWhiteSpace(file.FolderPattern) || !Path.IsPathFullyQualified(folder))
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.FolderInvalid, file.FolderPattern);
        }

        var root = Path.GetFullPath(folder);
        var target = Path.GetFullPath(Path.Combine(root, file.FileName));

        // Threat T2: the name comes from document content; the result must be a plain file directly inside the folder.
        var inside = string.Equals(Path.GetDirectoryName(target), root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
            && !file.FileName.Contains("..", StringComparison.Ordinal);
        return inside ? (folder, root, target) : OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.OutsideFolder, file.FileName);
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

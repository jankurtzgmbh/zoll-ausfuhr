using ZollAusfuhr.Application.Declarations;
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
            if (file.NameFollows is { } main && (main < 0 || main >= targets.Count))
            {
                throw new ArgumentException("A companion file must follow an earlier file of the batch.", nameof(files));
            }

            var resolved = Resolve(file.NameFollows is { } leader
                ? file with { FileName = Path.GetFileNameWithoutExtension(targets[leader].Target) + file.NameSuffix + Path.GetExtension(file.FileName) }
                : file);
            if (!resolved.IsSuccess)
            {
                return resolved.Error!;
            }

            var (folder, root, target) = resolved.Value;
            if (file.MakeNameUnique && file.NameFollows is null)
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
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            var left = Undo(moved);
            var folder = targets.Count > 0 ? targets[0].Folder : string.Empty;
            return left.Count == 0
                ? new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.WriteFailed, [folder]) { Detail = exception.Message }
                : new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.RollbackFailed, [string.Join("; ", left)]) { Detail = exception.Message };
        }
        catch (OperationCanceledException)
        {
            // The caller gets the cancellation, so the files that could not be removed are named in the exception message.
            var left = Undo(moved);
            if (left.Count > 0)
            {
                throw new OperationCanceledException($"Not removed: {string.Join("; ", left)}");
            }

            throw;
        }
        finally
        {
            temps.ForEach(temp => TryDelete(temp));
        }
    }

    // Takes back the files that were already given their names, last first; returns those that could not be removed (they would be
    // left behind without anybody knowing, so the error names them).
    private static List<string> Undo(List<string> moved)
    {
        var left = new List<string>();
        foreach (var path in Enumerable.Reverse(moved))
        {
            if (!TryDelete(path))
            {
                left.Add(path);
            }
        }

        moved.Clear();
        return left;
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

        // Names that point elsewhere come first (Windows resolves "nul" or "a:b" to a device or a stream before any later check could see them).
        if (file.FileName.Contains("..", StringComparison.Ordinal) || file.FileName.AsSpan().IndexOfAny('/', '\\') >= 0)
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.OutsideFolder, file.FileName);
        }

        // The name comes from document content: a device name (CON, NUL, COM1, ...), a trailing dot or a colon would not create a file
        // on Windows (or an alternate data stream), so it is refused before anything is written.
        if (!FileNames.IsUsable(file.FileName))
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.FileNameInvalid, file.FileName);
        }

        string root;
        string target;
        try
        {
            root = Path.GetFullPath(folder);
            target = Path.GetFullPath(Path.Combine(root, file.FileName));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.FolderInvalid, file.FolderPattern) with { Detail = exception.Message };
        }

        // Threat T2: the name comes from document content; the result must be a plain file directly inside the folder.
        var inside = string.Equals(Path.GetDirectoryName(target), root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), StringComparison.OrdinalIgnoreCase)
            && !file.FileName.Contains("..", StringComparison.Ordinal);
        if (!inside)
        {
            return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.OutsideFolder, file.FileName);
        }

        return (folder, root, target);
    }

    /// <inheritdoc/>
    public bool Exists(string folderPattern, string tenantId, string fileName)
    {
        ArgumentNullException.ThrowIfNull(folderPattern);
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(fileName);
        var resolved = Resolve(new NewFile(folderPattern, tenantId, fileName, []));
        return resolved.IsSuccess && File.Exists(resolved.Value.Target);
    }

    /// <inheritdoc/>
    public void Remove(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryDelete(path);
    }

    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return !File.Exists(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A leftover temporary file is harmless; it must not hide the original error. The caller decides what a file that stays means.
            return false;
        }
    }
}

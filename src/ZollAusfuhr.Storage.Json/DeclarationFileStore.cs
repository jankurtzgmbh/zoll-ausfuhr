using ZollAusfuhr.Application.Declarations;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Storage.Json;

/// <summary>Writes declaration files into the output folder: temporary file first, then moved; never replaces a file.</summary>
/// <param name="documentsFolder">The documents folder of the user (<c>%DOCUMENTS%</c>).</param>
public sealed class DeclarationFileStore(string documentsFolder) : IDeclarationFileStore
{
    private const int MaxNameNumber = 1000;

    /// <summary>For tests: tells that a file cannot be taken back because another program holds it (Windows locks are not enforced by moves on other systems).</summary>
    internal Func<string, bool>? IsLocked { get; init; }

    /// <summary>For tests: called after a file of a batch was given its name, before the next one is.</summary>
    internal Action<string>? AfterMove { get; init; }

    /// <summary>For tests: gives a file its name (temporary path, final path); a share can carry out the move and still report a failure.</summary>
    internal Action<string, string> Move { get; init; } = File.Move;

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

        // A folder made here would be one the customs software does not know: the export would look complete and never be imported.
        for (var index = 0; index < files.Count; index++)
        {
            if (files[index].PickedUp && !Directory.Exists(targets[index].Root))
            {
                return OperationError.Create(ErrorKind.NotFound, ExportMessageKeys.ImportFolderMissing, targets[index].Folder);
            }
        }

        var temps = new List<string>();
        var moved = new List<string>();
        string? vanished = null;
        try
        {
            for (var index = 0; index < targets.Count; index++)
            {
                var (_, root, target, content) = targets[index];
                if (!files[index].PickedUp)
                {
                    Directory.CreateDirectory(root);
                }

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

            if (SharedFolder(files, temps, targets) is { } shared)
            {
                return shared;
            }

            // Every file is complete on disk; now the names. Without overwrite: a file that appeared in the meantime is not replaced.
            for (var index = 0; index < targets.Count; index++)
            {
                try
                {
                    Move(temps[index], targets[index].Target);
                }
                catch (Exception exception) when ((exception is IOException or UnauthorizedAccessException) && !IsStillThere(temps[index]))
                {
                    // The connection can break after the server has renamed the file: the move fails here although the file has its name.
                    // If it is there with our content it is taken back like the others. If not, a declaration file may have been picked up.
                    if (HasContent(targets[index].Target, targets[index].Content))
                    {
                        moved.Add(targets[index].Target);
                    }
                    else if (files[index].PickedUp)
                    {
                        vanished = targets[index].Target;
                    }

                    throw;
                }

                moved.Add(targets[index].Target);
                AfterMove?.Invoke(targets[index].Target);
            }

            temps.Clear();
            return moved;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            var (left, gone) = Undo(moved, vanished);
            var folder = targets.Count > 0 ? targets[0].Folder : string.Empty;
            if (gone is not null)
            {
                return new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.RollbackFileGone, [gone, string.Join("; ", left)]) { Detail = exception.Message };
            }

            return left.Count == 0
                ? new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.WriteFailed, [folder]) { Detail = exception.Message }
                : new OperationError(ErrorKind.StorageFailure, ExportMessageKeys.RollbackFailed, [string.Join("; ", left)]) { Detail = exception.Message };
        }
        catch (OperationCanceledException)
        {
            // The caller gets the cancellation, so the files that could not be removed are named in the exception message.
            var (left, gone) = Undo(moved, vanished);
            if (gone is not null)
            {
                throw new OperationCanceledException($"Already gone when taken back: {gone}; not removed: {string.Join("; ", left)}");
            }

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

    // The same folder can have several paths (a drive letter and the share behind it, a link): comparing the paths does not tell, but the
    // temporary file of a copy that is also seen in the folder the customs software reads does.
    private static OperationError? SharedFolder(IReadOnlyList<NewFile> files, List<string> temps, List<(string Folder, string Root, string Target, byte[] Content)> targets)
    {
        for (var copy = 0; copy < files.Count; copy++)
        {
            for (var picked = 0; picked < files.Count; picked++)
            {
                if (!files[copy].PickedUp
                    && files[picked].PickedUp
                    && string.Equals(Path.GetExtension(targets[copy].Target), Path.GetExtension(targets[picked].Target), StringComparison.OrdinalIgnoreCase)
                    && File.Exists(Path.Combine(targets[picked].Root, Path.GetFileName(temps[copy]))))
                {
                    return OperationError.Create(ErrorKind.Invalid, ExportMessageKeys.FolderShared, targets[copy].Folder, targets[picked].Folder);
                }
            }
        }

        return null;
    }

    // Takes back the files that were already given their names, last first; returns those that could not be removed (they would be
    // left behind without anybody knowing, so the error names them). A file that is no longer there was not taken back by this
    // process: another program (the customs software) may have picked it up and imported it. Then the files written before it (its
    // invoice, the archive copies, earlier declaration files) are kept as they are, and the file is returned as gone. The same holds
    // for a file that cannot be taken back because it is locked (being read): it and everything written before it stays, and all of
    // them are returned as left. The caller names a file of which it is not known whether it got its name (vanished): it counts as gone.
    private (List<string> Left, string? Gone) Undo(List<string> moved, string? vanished)
    {
        var left = new List<string>();
        var gone = vanished;
        var blocked = false;
        foreach (var path in Enumerable.Reverse(moved))
        {
            if (gone is not null || blocked)
            {
                left.Add(path);
                continue;
            }

            switch (TakeBack(path))
            {
                case TakenBack.Removed:
                    break;
                case TakenBack.Gone:
                    gone = path;
                    break;
                default:
                    // Locked: the customs software may be reading it right now. Nothing written before it is taken back, or the file
                    // would be left without its invoice and archive copy.
                    left.Add(path);
                    blocked = true;
                    break;
            }
        }

        moved.Clear();
        left.Reverse();
        return (left, gone);
    }

    // Whether the temporary file is proven to be there, so that a failed move did nothing. File.Exists alone also says "no" while a virus
    // scanner holds the file, and may answer from the cache of the share; opening the file asks the server.
    private static bool IsStillThere(string temp)
    {
        try
        {
            using var stream = new FileStream(temp, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return true;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return File.Exists(temp);
        }
    }

    private static bool HasContent(string path, byte[] content)
    {
        try
        {
            return new FileInfo(path).Length == content.Length && File.ReadAllBytes(path).AsSpan().SequenceEqual(content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // The file is first moved to a temporary name: only a move that succeeds proves that this process still had the file. A plain
    // delete of a file that is no longer there succeeds as well and would hide that somebody else took it.
    private TakenBack TakeBack(string path)
    {
        if (IsLocked?.Invoke(path) == true)
        {
            return TakenBack.Left;
        }

        var temp = Path.Combine(Path.GetDirectoryName(path)!, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.Move(path, temp);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return TakenBack.Gone;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // In use (the customs software is reading it) or not allowed: the file stays where it is.
            return File.Exists(path) ? TakenBack.Left : TakenBack.Gone;
        }

        // Under the temporary name nothing picks the file up any more; a temporary file that cannot be deleted is harmless.
        TryDelete(temp);
        return TakenBack.Removed;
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
    public FilePresence Probe(string folderPattern, string tenantId, string fileName)
    {
        ArgumentNullException.ThrowIfNull(folderPattern);
        ArgumentNullException.ThrowIfNull(tenantId);
        ArgumentNullException.ThrowIfNull(fileName);
        var resolved = Resolve(new NewFile(folderPattern, tenantId, fileName, []));
        if (!resolved.IsSuccess)
        {
            return FilePresence.Unknown;
        }

        try
        {
            _ = File.GetAttributes(resolved.Value.Target);
            return FilePresence.Present;
        }
        catch (FileNotFoundException)
        {
            // Not there is only proven if the folder itself could be reached: on an offline share the same exception type may come.
            return Directory.Exists(resolved.Value.Root) ? FilePresence.Absent : FilePresence.Unknown;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return FilePresence.Unknown;
        }
    }

    /// <inheritdoc/>
    public bool HasFolder(string folderPattern, string tenantId) =>
        ResolveFolder(folderPattern, tenantId) is { } folder && Directory.Exists(folder);

    /// <inheritdoc/>
    public bool IsOnLocalDrive(string folderPattern, string tenantId)
    {
        var root = ResolveFolder(folderPattern, tenantId) is { } folder ? Path.GetPathRoot(folder) : null;

        // DriveInfo takes a drive only; the root of a share (\\server\share) is none.
        return !string.IsNullOrEmpty(root) && !root.StartsWith(@"\\", StringComparison.Ordinal) && new DriveInfo(root).DriveType != DriveType.Network;
    }

    /// <inheritdoc/>
    public string? ResolveFolder(string folderPattern, string tenantId)
    {
        ArgumentNullException.ThrowIfNull(folderPattern);
        ArgumentNullException.ThrowIfNull(tenantId);
        var resolved = Resolve(new NewFile(folderPattern, tenantId, "x.xml", []));
        return resolved.IsSuccess ? resolved.Value.Root : null;
    }

    /// <inheritdoc/>
    public void Remove(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        TryDelete(path);
    }

    private enum TakenBack
    {
        Removed,
        Left,
        Gone,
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

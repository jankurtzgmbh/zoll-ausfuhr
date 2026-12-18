using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Storage.Json.Files;

/// <summary>
/// An exclusive writer lock: a sidecar file held open with <see cref="FileShare.None"/> and deleted on close.
/// The handle (not the file's existence) is the lock, so a crashed process never leaves a stale lock behind.
/// </summary>
internal sealed class FileLock : IDisposable
{
    private readonly FileStream _handle;

    private FileLock(FileStream handle) => _handle = handle;

    public static async Task<Result<FileLock>> AcquireAsync(
        string targetPath, string itemName, JsonStorageOptions options, TimeProvider timeProvider, CancellationToken cancellationToken)
    {
        var lockPath = targetPath + ".lock";
        var deadline = timeProvider.GetUtcNow() + options.LockTimeout;
        while (true)
        {
            var handle = TryOpen(lockPath);
            if (handle is not null)
            {
                return new FileLock(handle);
            }

            if (timeProvider.GetUtcNow() >= deadline)
            {
                return OperationError.Create(ErrorKind.Locked, StorageMessageKeys.Locked, itemName);
            }

            await Task.Delay(options.LockRetryDelay, timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => _handle.Dispose();

    private static FileStream? TryOpen(string lockPath)
    {
        try
        {
            return new FileStream(
                lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            // A lock file being deleted by its previous holder can briefly deny access.
            return null;
        }
    }
}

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
            var (handle, held) = TryOpen(lockPath);
            if (handle is not null)
            {
                return new FileLock(handle);
            }

            if (timeProvider.GetUtcNow() >= deadline)
            {
                // Only a sharing violation means another writer; anything else (e.g. missing rights) is a failure.
                return held
                    ? OperationError.Create(ErrorKind.Locked, StorageMessageKeys.Locked, itemName)
                    : OperationError.Create(ErrorKind.StorageFailure, StorageMessageKeys.Failure, itemName) with { Detail = "lock file not accessible" };
            }

            await Task.Delay(options.LockRetryDelay, timeProvider, cancellationToken).ConfigureAwait(false);
        }
    }

    public void Dispose() => _handle.Dispose();

    private const int SharingViolation = unchecked((int)0x80070020);

    /// <returns>The handle, or null and whether the failure was a sharing violation (lock held by another writer).</returns>
    private static (FileStream? Handle, bool HeldByOther) TryOpen(string lockPath)
    {
        try
        {
            return (new FileStream(
                lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose), false);
        }
        catch (IOException exception)
        {
            return (null, exception.HResult == SharingViolation);
        }
        catch (UnauthorizedAccessException)
        {
            // A lock file being deleted by its previous holder briefly denies access; retried until the deadline.
            return (null, false);
        }
    }
}

namespace ZollAusfuhr.Storage.Json.Files;

/// <summary>Replaces a file so that readers see either the old or the new content, never a partial one.</summary>
internal static class AtomicFile
{
    public static async Task WriteAsync(string targetPath, byte[] content, CancellationToken cancellationToken)
    {
        var folder = Path.GetDirectoryName(targetPath)!;
        Directory.CreateDirectory(folder);
        var tempPath = Path.Combine(folder, $".{Path.GetFileName(targetPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous))
            {
                await stream.WriteAsync(content, cancellationToken).ConfigureAwait(false);
                stream.Flush(flushToDisk: true);
            }

            Replace(tempPath, targetPath);
        }
        finally
        {
            File.Delete(tempPath);
        }
    }

    private static void Replace(string tempPath, string targetPath)
    {
        if (!File.Exists(targetPath))
        {
            File.Move(tempPath, targetPath);
            return;
        }

        try
        {
            File.Replace(tempPath, targetPath, destinationBackupFileName: null, ignoreMetadataErrors: true);
        }
        catch (IOException)
        {
            // Some network shares do not support ReplaceFile; overwrite instead. The writer still holds the lock.
            File.Move(tempPath, targetPath, overwrite: true);
        }
    }
}

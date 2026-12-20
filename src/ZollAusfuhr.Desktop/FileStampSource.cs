using System.Globalization;
using ZollAusfuhr.Desktop.Presentation.Documents;

namespace ZollAusfuhr.Desktop;

/// <summary>Stamps a file with its size and the time of its last change.</summary>
internal sealed class FileStampSource : IFileStampSource
{
    /// <inheritdoc/>
    public string? StampOf(string path)
    {
        try
        {
            var info = new FileInfo(path);
            return info.Exists ? string.Create(CultureInfo.InvariantCulture, $"{info.Length}:{info.LastWriteTimeUtc.Ticks}") : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }
}

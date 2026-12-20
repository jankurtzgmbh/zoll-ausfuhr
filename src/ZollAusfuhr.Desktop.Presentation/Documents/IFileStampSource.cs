namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>Tells whether a file is still the one that was checked, without the presentation touching the file system.</summary>
public interface IFileStampSource
{
    /// <summary>Gets a text that changes when the file is replaced or changed (size and time of the last change).</summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>The stamp, or <see langword="null"/> if the file cannot be read.</returns>
    string? StampOf(string path);
}

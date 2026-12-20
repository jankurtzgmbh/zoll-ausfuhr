using ZollAusfuhr.Desktop.Presentation.Entries;

namespace ZollAusfuhr.Desktop.Presentation.Documents;

/// <summary>One PDF in the list. One PDF is one entry, however many invoices it holds.</summary>
public sealed class DocumentEntry
{
    internal DocumentEntry(int id, string path)
    {
        Id = id;
        Path = path;
        var separator = path.LastIndexOfAny(['\\', '/']);
        FileName = separator < 0 ? path : path[(separator + 1)..];
    }

    /// <summary>
    /// Gets the identity of the document in its list. It never changes and is never used again, however many documents are added or removed
    /// before or after it; the selection of the list is kept by it, not by the position.
    /// </summary>
    public int Id { get; }

    /// <summary>Gets the full path of the PDF.</summary>
    public string Path { get; }

    /// <summary>Gets the file name without the folder.</summary>
    public string FileName { get; }

    /// <summary>Gets where the document stands.</summary>
    public DocumentStatus Status { get; internal set; } = DocumentStatus.Queued;

    /// <summary>Gets what the check found, or <see langword="null"/> until the document was checked.</summary>
    public DocumentCheck? Check { get; internal set; }

    /// <summary>Gets what the user gave by hand for this document; the check takes it into account.</summary>
    public ManualInput Manual { get; internal set; } = ManualInput.None;

    internal bool Recheck { get; set; }

    /// <summary>Gets or sets the size and time of the file when its check started; <see langword="null"/> if it could not be read then.</summary>
    internal FileStamp? Stamp { get; set; }

    internal CancellationTokenSource? Cancellation { get; set; }
}

/// <summary>The size and the time of the last change of a file, to tell whether it is still the file that was checked.</summary>
/// <param name="Length">The size in bytes.</param>
/// <param name="LastWriteUtc">The time of the last change.</param>
internal sealed record FileStamp(long Length, DateTime LastWriteUtc);

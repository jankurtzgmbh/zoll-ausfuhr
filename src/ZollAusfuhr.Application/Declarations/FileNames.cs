namespace ZollAusfuhr.Application.Declarations;

/// <summary>Rules for file names that come from document content (invoice numbers) and must work on Windows.</summary>
public static class FileNames
{
    private const int MaxLength = 255;
    private const string InvalidCharacters = "\\/:*?\"<>|";

    private static readonly HashSet<string> DeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", "CLOCK$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    /// <summary>Replaces what a file name must not contain (control characters and <c>\ / : * ? " &lt; &gt; |</c>) with an underscore.</summary>
    /// <param name="text">The text, for example an invoice number.</param>
    /// <returns>The text as a safe part of a file name.</returns>
    public static string Safe(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return string.Concat(text.Select(character => char.IsControl(character) || InvalidCharacters.Contains(character, StringComparison.Ordinal) ? '_' : character));
    }

    /// <summary>Puts an underscore before a name that Windows reads as a device (<c>CON.pdf</c>, <c>nul.txt</c>) and replaces a trailing dot or space.</summary>
    /// <param name="fileName">The file name without a folder.</param>
    /// <returns>A name that can be created as a file.</returns>
    public static string AvoidDeviceName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        var name = fileName.Length > 0 && (fileName[^1] is '.' or ' ') ? fileName.TrimEnd('.', ' ') + "_" : fileName;
        return IsDeviceName(name) ? "_" + name : name;
    }

    /// <summary>Checks that a file name can be created on Windows.</summary>
    /// <param name="fileName">The file name without a folder.</param>
    /// <returns><see langword="false"/> for an empty or too long name, for forbidden characters, a trailing dot or space, and device names.</returns>
    public static bool IsUsable(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        return fileName.Length is > 0 and <= MaxLength
            && !fileName.Any(character => char.IsControl(character) || InvalidCharacters.Contains(character, StringComparison.Ordinal))
            && fileName[^1] is not ('.' or ' ')
            && !IsDeviceName(fileName);
    }

    // Windows ignores everything from the first dot on (and spaces before it): "CON.tar.gz" and "NUL .txt" are devices too.
    private static bool IsDeviceName(string fileName)
    {
        var dot = fileName.IndexOf('.', StringComparison.Ordinal);
        var stem = (dot < 0 ? fileName : fileName[..dot]).TrimEnd(' ');
        return DeviceNames.Contains(stem);
    }
}

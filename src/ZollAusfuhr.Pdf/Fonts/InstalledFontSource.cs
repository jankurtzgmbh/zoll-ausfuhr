using System.Collections.Concurrent;
using ZollAusfuhr.Application.Ports;

namespace ZollAusfuhr.Pdf.Fonts;

/// <summary>
/// Finds the installed TrueType font that goes with the name of a font of an invoice, for a small list of well known families
/// (Arial, Calibri, Calibri Light, Segoe UI, Verdana, Tahoma) in the font folders of Windows and of the user. Only the file name
/// pattern of these families is known, so a name that is not in the list (or a style that is not) finds nothing and the text is set in Noto Sans.
/// Whether the font has the characters and may be embedded is decided by the caller.
/// </summary>
public sealed class InstalledFontSource : IFontSource
{
    private const int MaxFileSize = 32 * 1024 * 1024;

    // Normalised family name -> files of regular, bold, italic and bold italic.
    private static readonly (string Family, string?[] Files)[] Families =
    [
        ("calibrilight", ["calibril.ttf", null, "calibrili.ttf", null]),
        ("calibri", ["calibri.ttf", "calibrib.ttf", "calibrii.ttf", "calibriz.ttf"]),
        ("segoeui", ["segoeui.ttf", "segoeuib.ttf", "segoeuii.ttf", "segoeuiz.ttf"]),
        ("arial", ["arial.ttf", "arialbd.ttf", "ariali.ttf", "arialbi.ttf"]),
        ("verdana", ["verdana.ttf", "verdanab.ttf", "verdanai.ttf", "verdanaz.ttf"]),
        ("tahoma", ["tahoma.ttf", "tahomabd.ttf", null, null]),
    ];

    private readonly IReadOnlyList<string> folders;
    private readonly ConcurrentDictionary<string, InstalledFont?> found = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="InstalledFontSource"/> class.</summary>
    /// <param name="folders">The folders to look in, in order of preference; a folder that does not exist is skipped.</param>
    public InstalledFontSource(IEnumerable<string> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        this.folders = [.. folders.Where(folder => !string.IsNullOrWhiteSpace(folder))];
    }

    /// <summary>Gets the source for the font folders of Windows and of the current user; on another system it finds nothing.</summary>
    /// <returns>The source.</returns>
    public static InstalledFontSource ForCurrentUser() => new(
    [
        Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows", "Fonts"),
    ]);

    /// <inheritdoc/>
    public InstalledFont? Find(string fontName)
    {
        ArgumentNullException.ThrowIfNull(fontName);
        var name = StripTag(fontName);
        return found.GetOrAdd(name, Look);
    }

    /// <summary>The name of a font without the subset tag (six capital letters and a plus sign).</summary>
    internal static string StripTag(string fontName) =>
        fontName.Length > 7 && fontName[6] == '+' && fontName.AsSpan(0, 6).IndexOfAnyExceptInRange('A', 'Z') < 0 ? fontName[7..] : fontName;

    /// <summary>The file name for a PDF font name, or null if the family or the style is not known.</summary>
    internal static string? FileFor(string name)
    {
        var flat = new string([.. name.ToLowerInvariant().Where(character => character is not ('-' or ',' or ' ' or '_'))]);
        if (flat.EndsWith("mt", StringComparison.Ordinal))
        {
            flat = flat[..^2];
        }

        foreach (var (family, files) in Families)
        {
            if (!flat.StartsWith(family, StringComparison.Ordinal))
            {
                continue;
            }

            var style = flat[family.Length..];
            var bold = style.Contains("bold", StringComparison.Ordinal);
            var italic = style.Contains("italic", StringComparison.Ordinal) || style.Contains("oblique", StringComparison.Ordinal);
            var rest = style.Replace("bold", string.Empty, StringComparison.Ordinal).Replace("italic", string.Empty, StringComparison.Ordinal)
                .Replace("oblique", string.Empty, StringComparison.Ordinal).Replace("regular", string.Empty, StringComparison.Ordinal)
                .Replace("roman", string.Empty, StringComparison.Ordinal).Replace("normal", string.Empty, StringComparison.Ordinal);
            return rest.Length == 0 ? files[(bold ? 1 : 0) + (italic ? 2 : 0)] : null;
        }

        return null;
    }

    private InstalledFont? Look(string name)
    {
        var file = FileFor(name);
        if (file is null)
        {
            return null;
        }

        foreach (var folder in folders)
        {
            var path = Path.Combine(folder, file);
            try
            {
                if (File.Exists(path) && new FileInfo(path).Length is > 0 and <= MaxFileSize)
                {
                    return new InstalledFont(name, File.ReadAllBytes(path));
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // An unreadable font file is as good as none.
            }
        }

        return null;
    }
}

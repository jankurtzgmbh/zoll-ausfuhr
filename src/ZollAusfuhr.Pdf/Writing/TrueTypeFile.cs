using System.Buffers.Binary;
using System.Text;

namespace ZollAusfuhr.Pdf.Writing;

/// <summary>Reads the few facts of a TrueType file that decide whether it may be embedded (OpenType specification, tables <c>glyf</c> and <c>OS/2</c>).</summary>
internal static class TrueTypeFile
{
    private const ushort RestrictedLicense = 0x0002;
    private const ushort NoSubsetting = 0x0100;
    private const ushort BitmapOnly = 0x0200;

    /// <summary>
    /// Whether the file is a single TrueType font with outlines (no collection, no CFF) that allows to embed a subset: the <c>fsType</c> of
    /// its <c>OS/2</c> table must not say "restricted license embedding", "no subsetting" or "bitmap embedding only". A font without
    /// <c>OS/2</c> table states no restriction.
    /// </summary>
    public static bool MayBeEmbedded(byte[] file)
    {
        if (file.Length < 12)
        {
            return false;
        }

        var span = file.AsSpan();
        var version = BinaryPrimitives.ReadUInt32BigEndian(span);
        if (version is not 0x00010000 and not 0x74727565)
        {
            // "OTTO" (CFF outlines) and "ttcf" (collections) are not embedded; the text is set in Noto Sans.
            return false;
        }

        int count = BinaryPrimitives.ReadUInt16BigEndian(span[4..]);
        var hasOutlines = false;
        ushort fsType = 0;
        for (var i = 0; i < count; i++)
        {
            var entry = 12 + (i * 16);
            if (entry + 16 > file.Length)
            {
                return false;
            }

            var tag = Encoding.ASCII.GetString(span.Slice(entry, 4));
            var offset = BinaryPrimitives.ReadUInt32BigEndian(span[(entry + 8)..]);
            var length = BinaryPrimitives.ReadUInt32BigEndian(span[(entry + 12)..]);
            if (offset + (long)length > file.Length)
            {
                return false;
            }

            if (tag == "glyf" && length > 0)
            {
                hasOutlines = true;
            }
            else if (tag == "OS/2" && length >= 10)
            {
                fsType = BinaryPrimitives.ReadUInt16BigEndian(span[((int)offset + 8)..]);
            }
        }

        return hasOutlines && (fsType & (RestrictedLicense | NoSubsetting | BitmapOnly)) == 0;
    }

    /// <summary>A font name that is safe as a PDF name: letters, digits, hyphen and underscore.</summary>
    public static string SafeName(string name)
    {
        var safe = new string([.. name.Select(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' ? character : '-')]);
        return safe.Length == 0 ? "InstalledFont" : safe;
    }
}

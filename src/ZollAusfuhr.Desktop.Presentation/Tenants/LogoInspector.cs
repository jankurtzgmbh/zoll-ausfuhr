using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Resources;

namespace ZollAusfuhr.Desktop.Presentation.Tenants;

/// <summary>
/// Checks a logo file against the rules of <c>docs/ui-guidelines.md</c> 2.1 before it is decoded: PNG or JPEG, at most 1 MB,
/// at most 2000 × 2000 pixels. The size is read from the file header, so an oversized or damaged file is never decoded.
/// </summary>
public static class LogoInspector
{
    /// <summary>The largest width and height of a logo in pixels.</summary>
    public const int MaxPixels = 2000;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Checks the content of a logo file.</summary>
    /// <param name="content">The file content.</param>
    /// <returns>The logo, or the German message that says why it is rejected.</returns>
    public static (LogoView? Logo, string? Problem) Inspect(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content.Length > ITenantLogoSource.MaxBytes)
        {
            return (null, DesktopText.Get("Logo_TooLarge"));
        }

        var size = ReadPng(content) ?? ReadJpeg(content);
        if (size is null)
        {
            return (null, DesktopText.Get("Logo_Format"));
        }

        var (width, height) = size.Value;
        if (width is < 1 or > MaxPixels || height is < 1 or > MaxPixels)
        {
            return (null, DesktopText.Get("Logo_Dimensions"));
        }

        return (new LogoView(content, width, height), null);
    }

    // The first chunk of a PNG is IHDR: length (4), "IHDR" (4), width (4), height (4), all big-endian.
    private static (int Width, int Height)? ReadPng(byte[] data)
    {
        if (data.Length < 24 || !data.AsSpan(0, PngSignature.Length).SequenceEqual(PngSignature)
            || data[12] != (byte)'I' || data[13] != (byte)'H' || data[14] != (byte)'D' || data[15] != (byte)'R')
        {
            return null;
        }

        return (ReadInt(data, 16), ReadInt(data, 20));
    }

    // A JPEG is a series of marker segments; the size is in the first start-of-frame segment.
    private static (int Width, int Height)? ReadJpeg(byte[] data)
    {
        if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8)
        {
            return null;
        }

        var position = 2;
        while (position + 4 <= data.Length)
        {
            if (data[position] != 0xFF)
            {
                return null;
            }

            var marker = data[position + 1];
            if (marker == 0xFF)
            {
                position++;
                continue;
            }

            if (marker is 0x01 or (>= 0xD0 and <= 0xD7))
            {
                position += 2;
                continue;
            }

            if (marker is 0xD9 or 0xDA)
            {
                return null;
            }

            var length = (data[position + 2] << 8) | data[position + 3];
            var isStartOfFrame = marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC);
            if (isStartOfFrame)
            {
                return position + 9 <= data.Length
                    ? ((data[position + 7] << 8) | data[position + 8], (data[position + 5] << 8) | data[position + 6])
                    : null;
            }

            if (length < 2)
            {
                return null;
            }

            position += 2 + length;
        }

        return null;
    }

    private static int ReadInt(byte[] data, int offset) =>
        (int)(((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3]);
}

namespace ZollAusfuhr.Desktop.Presentation.Tests;

/// <summary>Minimal image headers: only what the logo check reads, built by hand so that the tests do not need a graphics library.</summary>
internal static class LogoTestImages
{
    public static byte[] Png(int width, int height)
    {
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];
        return [.. header, .. BigEndian(width), .. BigEndian(height), 8, 6, 0, 0, 0];
    }

    /// <summary>A JPEG with a comment segment before the start-of-frame segment, as many cameras and editors write.</summary>
    public static byte[] Jpeg(int width, int height)
    {
        byte[] start = [0xFF, 0xD8, 0xFF, 0xFE, 0x00, 0x05, (byte)'a', (byte)'b', (byte)'c'];
        byte[] frame = [0xFF, 0xC0, 0x00, 0x11, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 3];
        return [.. start, .. frame, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1];
    }

    private static byte[] BigEndian(int value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];
}

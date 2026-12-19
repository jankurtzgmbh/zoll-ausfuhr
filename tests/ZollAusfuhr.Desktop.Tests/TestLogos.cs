using System.Drawing.Imaging;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Tests;

/// <summary>Real PNG files with synthetic content for the tests of logo drawing.</summary>
internal static class TestLogos
{
    public static LogoView Png(int width, int height)
    {
        using var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.SteelBlue);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return new LogoView(stream.ToArray(), width, height);
    }

    /// <summary>A file with a valid PNG header that cannot be decoded: the header check passes, the image is damaged.</summary>
    public static LogoView Damaged()
    {
        byte[] header = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R', 0, 0, 0, 10, 0, 0, 0, 10, 8, 6];
        return new LogoView(header, 10, 10);
    }
}

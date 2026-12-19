using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Tools.DesktopScreenshots;

/// <summary>Logos drawn for the screenshots: synthetic shapes and invented names, no real logo of any company.</summary>
internal static class SampleLogos
{
    /// <summary>A wide logo (4:1): a coloured mark and a word.</summary>
    public static LogoView Wide() => Draw(800, 200, Color.FromArgb(0x1B, 0x5E, 0x20), "MUSTER MÖBEL");

    /// <summary>A square logo (1:1).</summary>
    public static LogoView Square() => Draw(400, 400, Color.FromArgb(0x8A, 0x2B, 0x1C), "BW");

    /// <summary>A portrait logo (2:3), which appears narrow but whole.</summary>
    public static LogoView Portrait() => Draw(400, 600, Color.FromArgb(0x3F, 0x3F, 0x8F), "P");

    private static LogoView Draw(int width, int height, Color colour, string text)
    {
        using var bitmap = new Bitmap(width, height);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            graphics.Clear(Color.White);
            using var brush = new SolidBrush(colour);
            graphics.FillRectangle(brush, 0, 0, width, height);
            using var font = new Font("Segoe UI Semibold", Math.Min(width, height) * 0.28f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var white = new SolidBrush(Color.White);
            var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            graphics.DrawString(text, font, white, new RectangleF(0, 0, width, height), format);
            using var pen = new Pen(Color.White, Math.Max(4, width / 100f));
            graphics.DrawRectangle(pen, pen.Width * 2, pen.Width * 2, width - (pen.Width * 4), height - (pen.Width * 4));
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, ImageFormat.Png);
        return new LogoView(stream.ToArray(), width, height);
    }
}

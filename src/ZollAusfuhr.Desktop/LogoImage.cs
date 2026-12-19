using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop;

/// <summary>
/// A decoded tenant logo that draws itself the way <c>docs/ui-guidelines.md</c> 2.1 asks: whole, with the proportions kept
/// (<em>contain</em>), scaled with high quality for the current DPI. A file that passed the header check can still be damaged;
/// then <see cref="IsDecoded"/> is <see langword="false"/> and nothing is drawn.
/// </summary>
internal sealed class LogoImage : IDisposable
{
    private readonly Image? image;

    public LogoImage(LogoView? logo)
    {
        image = Decode(logo);
    }

    /// <summary>Gets whether there is an image to draw.</summary>
    public bool IsDecoded => image is not null;

    /// <summary>Gets the size of the logo inside <paramref name="box"/> in device pixels, with the proportions kept.</summary>
    public Size Fit(Size box) =>
        image is null || box.Width <= 0 || box.Height <= 0 ? Size.Empty : ToSize(LogoFit.Contain(image.Width, image.Height, box.Width, box.Height));

    /// <summary>Draws the logo centred in <paramref name="area"/>.</summary>
    public void Draw(Graphics graphics, Rectangle area)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        // A box that is not laid out yet (width or height 0) has nothing to draw into.
        var size = Fit(area.Size);
        if (image is null || size.IsEmpty)
        {
            return;
        }

        var target = new Rectangle(area.X + ((area.Width - size.Width) / 2), area.Y + ((area.Height - size.Height) / 2), size.Width, size.Height);
        var state = graphics.Save();
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        graphics.SmoothingMode = SmoothingMode.HighQuality;

        // TileFlipXY keeps the edge pixels from fading into the background when the image is scaled down.
        using var attributes = new ImageAttributes();
        attributes.SetWrapMode(WrapMode.TileFlipXY);
        graphics.DrawImage(image, target, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
        graphics.Restore(state);
    }

    public void Dispose() => image?.Dispose();

    private static Size ToSize((int Width, int Height) size) => new(size.Width, size.Height);

    // A bitmap that does not depend on the stream it came from.
    private static Bitmap? Decode(LogoView? logo)
    {
        if (logo is null)
        {
            return null;
        }

        try
        {
            using var stream = new MemoryStream(logo.Content.ToArray());
            using var decoded = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: true);
            return new Bitmap(decoded);
        }
        catch (Exception exception) when (exception is ArgumentException or OutOfMemoryException or ExternalException)
        {
            return null;
        }
    }
}

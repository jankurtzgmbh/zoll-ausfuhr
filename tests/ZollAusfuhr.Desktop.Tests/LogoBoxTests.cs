using Shouldly;
using Xunit;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class LogoBoxTests
{
    [Theory]
    [InlineData(0, 48)]
    [InlineData(200, 0)]
    [InlineData(0, 0)]
    public void ABoxWithoutAreaDrawsNothingAndDoesNotThrow(int width, int height)
    {
        Sta.Run(() =>
        {
            using var box = new LogoBox(TestLogos.Png(100, 50), "Logo");
            using var bitmap = new Bitmap(10, 10);
            using var graphics = Graphics.FromImage(bitmap);
            using var image = new LogoImage(TestLogos.Png(100, 50));

            Should.NotThrow(() => image.Draw(graphics, new Rectangle(0, 0, width, height)));
            image.Fit(new Size(width, height)).ShouldBe(Size.Empty);
            box.Size = new Size(width, height);
            Should.NotThrow(() => box.DrawToBitmap(bitmap, new Rectangle(0, 0, 10, 10)));
        });
    }
}

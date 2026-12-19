using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Tenants;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class LogoFitTests
{
    private const int BoxWidth = Spacing.HeaderLogoMaxWidth;
    private const int BoxHeight = Spacing.HeaderLogoHeight;

    [Fact]
    public void WideLogoIsLimitedByTheWidth()
    {
        // 800 × 100 (8:1) in 200 × 48: the width is the limit, so the logo is 200 × 25.
        LogoFit.Contain(800, 100, BoxWidth, BoxHeight).ShouldBe((200, 25));
    }

    [Fact]
    public void SquareLogoIsLimitedByTheHeight()
    {
        LogoFit.Contain(500, 500, BoxWidth, BoxHeight).ShouldBe((48, 48));
    }

    [Fact]
    public void PortraitLogoIsNarrowButComplete()
    {
        // 2:3 in the header box: 32 × 48, nothing cropped.
        LogoFit.Contain(400, 600, BoxWidth, BoxHeight).ShouldBe((32, 48));
    }

    [Fact]
    public void SmallLogoIsScaledUpToTheBox()
    {
        LogoFit.Contain(24, 24, 96, 96).ShouldBe((96, 96));
    }

    [Fact]
    public void ExtremeProportionsKeepAtLeastOnePixel()
    {
        LogoFit.Contain(2000, 1, BoxWidth, BoxHeight).Height.ShouldBe(1);
    }

    [Theory]
    [InlineData(800, 100, 96, 96)]
    [InlineData(100, 800, 96, 96)]
    [InlineData(1234, 567, 200, 48)]
    public void ProportionsAreKept(int width, int height, int boxWidth, int boxHeight)
    {
        var (w, h) = LogoFit.Contain(width, height, boxWidth, boxHeight);

        w.ShouldBeLessThanOrEqualTo(boxWidth);
        h.ShouldBeLessThanOrEqualTo(boxHeight);
        ((double)w / h).ShouldBe((double)width / height, tolerance: 0.1 * width / height);
    }
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Documents;
using ZollAusfuhr.Desktop.Presentation.PdfView;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class PdfLimitsTests
{
    [Theory]
    [InlineData(800, 1131)]
    [InlineData(4000, 5657)]
    [InlineData(1, 1)]
    public void APictureWithinTheLimitsKeepsItsSize(int width, int height) =>
        PdfLimits.FitPicture(width, height).ShouldBe((width, height));

    [Theory]
    [InlineData(6000, 8485)]
    [InlineData(800, 200000)]
    [InlineData(4000, 8000)]
    [InlineData(200000, 800)]
    [InlineData(int.MaxValue, int.MaxValue)]
    public void ALargerPictureShrinksWithinEveryLimitAndKeepsItsProportions(int width, int height)
    {
        var (fitWidth, fitHeight) = PdfLimits.FitPicture(width, height);

        fitWidth.ShouldBeInRange(1, PdfLimits.MaxPictureWidth);
        fitHeight.ShouldBeInRange(1, PdfLimits.MaxPictureHeight);
        ((long)fitWidth * fitHeight).ShouldBeLessThanOrEqualTo(PdfLimits.MaxPicturePixels);
        if (height < 100_000 && width < 100_000)
        {
            ((double)fitWidth / fitHeight).ShouldBe((double)width / height, 0.01);
        }
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, -5)]
    public void ASizeOfZeroOrLessBecomesOnePixel(int width, int height) =>
        PdfLimits.FitPicture(width, height).ShouldBe((1, 1));

    [Fact]
    public void NormalPagesCanBeShown() =>
        PdfLimits.AreShowable([new PageSize(595, 842), new PageSize(842, 595)]).ShouldBeTrue();

    [Fact]
    public void NoPagesCannotBeShown() => PdfLimits.AreShowable([]).ShouldBeFalse();

    [Fact]
    public void TooManyPagesCannotBeShown() =>
        PdfLimits.AreShowable(Enumerable.Repeat(new PageSize(595, 842), PdfLimits.MaxPages + 1).ToList()).ShouldBeFalse();

    [Fact]
    public void TheMaximumNumberOfPagesCanBeShown() =>
        PdfLimits.AreShowable(Enumerable.Repeat(new PageSize(595, 842), PdfLimits.MaxPages).ToList()).ShouldBeTrue();

    [Theory]
    [InlineData(double.NaN, 842)]
    [InlineData(595, double.PositiveInfinity)]
    [InlineData(0, 842)]
    [InlineData(595, -1)]
    [InlineData(14401, 842)]
    [InlineData(595, 14401)]
    public void APageWithoutAUsableSizeCannotBeShown(double width, double height) =>
        PdfLimits.AreShowable([new PageSize(595, 842), new PageSize(width, height)]).ShouldBeFalse();
}

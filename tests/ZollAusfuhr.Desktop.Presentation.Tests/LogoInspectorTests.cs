using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Desktop.Presentation.Tenants;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class LogoInspectorTests
{
    [Fact]
    public void PngIsAcceptedWithItsSize()
    {
        var (logo, problem) = LogoInspector.Inspect(LogoTestImages.Png(600, 150));

        problem.ShouldBeNull();
        logo.ShouldNotBeNull();
        (logo.Width, logo.Height).ShouldBe((600, 150));
    }

    [Fact]
    public void JpegSizeIsReadFromTheStartOfFrameAfterOtherSegments()
    {
        var (logo, problem) = LogoInspector.Inspect(LogoTestImages.Jpeg(320, 200));

        problem.ShouldBeNull();
        (logo!.Width, logo.Height).ShouldBe((320, 200));
    }

    [Fact]
    public void TheLargestAllowedLogoIsAccepted()
    {
        LogoInspector.Inspect(LogoTestImages.Png(2000, 2000)).Problem.ShouldBeNull();
    }

    [Theory]
    [InlineData(2001, 100)]
    [InlineData(100, 2001)]
    [InlineData(0, 100)]
    public void WrongDimensionsAreRejectedWithAGermanMessage(int width, int height)
    {
        var (logo, problem) = LogoInspector.Inspect(LogoTestImages.Png(width, height));

        logo.ShouldBeNull();
        problem.ShouldBe("Das Logo ist größer als 2000 × 2000 Pixel.");
    }

    [Fact]
    public void FileOverOneMegabyteIsRejected()
    {
        var content = new byte[ITenantLogoSource.MaxBytes + 1];
        LogoTestImages.Png(10, 10).CopyTo(content, 0);

        var (logo, problem) = LogoInspector.Inspect(content);

        logo.ShouldBeNull();
        problem.ShouldBe("Das Logo ist größer als 1 MB.");
    }

    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0x47, 0x49, 0x46, 0x38, 0x39, 0x61, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 })] // GIF
    [InlineData(new byte[] { 0xFF, 0xD8 })]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xDA, 0, 2 })] // JPEG whose scan starts before any frame header
    public void OtherFormatsAndDamagedHeadersAreRejected(byte[] content)
    {
        var (logo, problem) = LogoInspector.Inspect(content);

        logo.ShouldBeNull();
        problem.ShouldBe("Das Logo muss eine PNG- oder JPEG-Datei sein.");
    }
}

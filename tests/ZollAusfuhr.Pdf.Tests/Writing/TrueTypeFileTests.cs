using Shouldly;
using Xunit;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class TrueTypeFileTests
{
    [Theory]
    [InlineData(0x0000, true)]
    [InlineData(0x0004, true)]
    [InlineData(0x0008, true)]
    [InlineData(0x0002, false)]
    [InlineData(0x0100, false)]
    [InlineData(0x0200, false)]
    [InlineData(0x0104, false)]
    public void OnlyFontsThatAllowSubsettingAreEmbedded(int fsType, bool allowed) =>
        TrueTypeFile.MayBeEmbedded(TestFonts.NotoWithFsType((ushort)fsType)).ShouldBe(allowed);

    [Fact]
    public void CollectionsCffFontsAndGarbageAreRefused()
    {
        var noto = TestFonts.Noto();
        TrueTypeFile.MayBeEmbedded(noto).ShouldBeTrue();
        TrueTypeFile.MayBeEmbedded([.. "OTTO"u8, .. noto[4..]]).ShouldBeFalse();
        TrueTypeFile.MayBeEmbedded([.. "ttcf"u8, .. noto[4..]]).ShouldBeFalse();
        TrueTypeFile.MayBeEmbedded(noto[..200]).ShouldBeFalse();
        TrueTypeFile.MayBeEmbedded([1, 2, 3]).ShouldBeFalse();
        TrueTypeFile.MayBeEmbedded([]).ShouldBeFalse();
    }

    [Fact]
    public void ANameBecomesAPdfName() =>
        TrueTypeFile.SafeName("Segoe UI/Bold ä").ShouldBe("Segoe-UI-Bold--");
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class ContrastTests
{
    public static TheoryData<TextColourPair> TextPairs => [.. Palette.TextPairs];

    [Fact]
    public void BlackOnWhiteHasTheHighestRatio()
    {
        Contrast.Ratio(Rgb.FromHex("#000000"), Rgb.FromHex("#FFFFFF")).ShouldBe(21d, 0.001);
    }

    [Fact]
    public void EqualColoursHaveRatioOne()
    {
        Contrast.Ratio(Rgb.FromHex("#777777"), Rgb.FromHex("#777777")).ShouldBe(1d, 0.001);
    }

    [Fact]
    public void RatioDoesNotDependOnTheOrder()
    {
        var a = Rgb.FromHex("#005FB8");
        var b = Rgb.FromHex("#F3F3F3");

        Contrast.Ratio(a, b).ShouldBe(Contrast.Ratio(b, a));
    }

    [Fact]
    public void GreyBelowTheLimitIsDetected()
    {
        // #959595 on white is about 3.0 : 1, a typical "light grey hint" that fails WCAG AA.
        Contrast.Ratio(Rgb.FromHex("#959595"), Rgb.FromHex("#FFFFFF")).ShouldBeLessThan(Contrast.MinimumForText);
    }

    [Theory]
    [MemberData(nameof(TextPairs))]
    public void EveryTextColourOfThePaletteIsReadableOnItsBackground(TextColourPair pair)
    {
        Contrast.Ratio(pair.Text, pair.Background).ShouldBeGreaterThanOrEqualTo(Contrast.MinimumForText, pair.Name);
    }

    [Fact]
    public void PaletteHasOneAccentOnly()
    {
        // One neutral blue for the primary action and the focus; the status "erzeugt" reuses it instead of a second blue.
        Palette.StatusCreated.ShouldBe(Palette.Accent);
    }

    [Theory]
    [InlineData("#005FB8", 0, 95, 184)]
    [InlineData("#ffffff", 255, 255, 255)]
    public void HexIsRead(string hex, byte r, byte g, byte b)
    {
        Rgb.FromHex(hex).ShouldBe(new Rgb(r, g, b));
    }

    [Theory]
    [InlineData("005FB8")]
    [InlineData("#05FB8")]
    [InlineData("#00GGB8")]
    public void InvalidHexIsRejected(string hex)
    {
        Should.Throw<FormatException>(() => Rgb.FromHex(hex));
    }
}

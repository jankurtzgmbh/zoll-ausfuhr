using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class SpacingTests
{
    [Theory]
    [InlineData(Spacing.Small)]
    [InlineData(Spacing.Medium)]
    [InlineData(Spacing.Large)]
    [InlineData(Spacing.HeaderLogoHeight)]
    [InlineData(Spacing.HeaderLogoMaxWidth)]
    public void SpacingFollowsTheEightPixelGrid(int value)
    {
        (value % Spacing.Unit).ShouldBe(0);
    }

    [Fact]
    public void LogoBoxMatchesTheGuidelines()
    {
        Spacing.HeaderLogoHeight.ShouldBe(48);
        Spacing.HeaderLogoMaxWidth.ShouldBe(200);
    }
}

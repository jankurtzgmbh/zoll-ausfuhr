using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Theming;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class ThemeTests
{
    [Fact]
    public void ThemeColoursAreThePaletteColours()
    {
        Theme.Window.ShouldBe(Theme.ToColor(Palette.Window));
        Theme.Text.ShouldBe(Theme.ToColor(Palette.Text));
        Theme.Accent.ShouldBe(Theme.ToColor(Palette.Accent));
        Theme.TextOnAccent.ShouldBe(Theme.ToColor(Palette.TextOnAccent));
    }

    [Fact]
    public void BodyFontIsSegoeUiNinePoint()
    {
        Theme.Body.Name.ShouldBe("Segoe UI");
        Theme.Body.SizeInPoints.ShouldBe(9f);
    }

    [Fact]
    public void EveryButtonIsANormalWindowsButton()
    {
        Sta.Run(() =>
        {
            using var primary = new Button();
            using var secondary = new Button();
            Theme.StylePrimary(primary);
            Theme.StyleSecondary(secondary);

            // The look of a normal Windows program: no coloured buttons; the primary action is the default button of its window.
            primary.FlatStyle.ShouldBe(FlatStyle.System);
            secondary.FlatStyle.ShouldBe(FlatStyle.System);
        });
    }
}

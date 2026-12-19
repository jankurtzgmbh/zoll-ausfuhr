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
    public void PrimaryButtonCarriesTheAccent()
    {
        Sta.Run(() =>
        {
            using var button = new Button();
            Theme.StylePrimary(button);

            button.BackColor.ShouldBe(Theme.Accent);
            button.ForeColor.ShouldBe(Theme.TextOnAccent);
        });
    }
}

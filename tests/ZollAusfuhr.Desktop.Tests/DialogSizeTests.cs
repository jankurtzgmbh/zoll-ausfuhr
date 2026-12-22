using Shouldly;
using Xunit;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class DialogSizeTests
{
    // A 14" laptop at 200 %: 3000 × 2000 pixels without the taskbar.
    private static readonly Rectangle Area = new(0, 0, 3000, 1904);
    private static readonly Size Frame = new(26, 71);

    [Fact]
    public void WithRoomTheDialogGetsTheWantedSizeCentredOverItsOwner()
    {
        var (bounds, smallest) = DialogSize.Place(new Size(1440, 1360), new Size(960, 640), Frame, new Rectangle(200, 100, 2600, 1500), Area);

        bounds.ShouldBe(new Rectangle(767, 134, 1466, 1431));
        smallest.ShouldBe(new Size(960, 640));
    }

    [Fact]
    public void ADialogLargerThanTheScreenIsCutToTheWorkingAreaAndSoIsItsMinimum()
    {
        var (bounds, smallest) = DialogSize.Place(new Size(3400, 2200), new Size(3100, 2000), Frame, Area, Area);

        bounds.ShouldBe(Area);
        smallest.ShouldBe(Area.Size);
    }

    [Fact]
    public void ADialogOverAnOwnerAtTheEdgeStaysOnTheScreen()
    {
        var secondScreen = new Rectangle(3000, 0, 1920, 1040);

        var (bounds, _) = DialogSize.Place(new Size(800, 600), new Size(400, 300), Frame, new Rectangle(4700, 900, 600, 400), secondScreen);

        secondScreen.Contains(bounds).ShouldBeTrue();
        bounds.Right.ShouldBe(secondScreen.Right);
        bounds.Bottom.ShouldBe(secondScreen.Bottom);
    }
}

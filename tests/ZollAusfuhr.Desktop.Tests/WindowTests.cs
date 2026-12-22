using Shouldly;
using Xunit;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class WindowTests
{
    [Fact]
    public void TheNextMainWindowIsOnTheScreenBeforeTheOneBeforeCloses()
    {
        Sta.Run(() =>
        {
            using var windows = new WindowSwitcher();
            using var first = new Form { Opacity = 0, ShowInTaskbar = false };
            using var second = new Form { Opacity = 0, ShowInTaskbar = false };
            windows.Show(first);
            first.Bounds = new Rectangle(40, 60, 500, 400);
            bool? visibleAtClose = null;
            first.FormClosing += (_, _) => visibleAtClose = second.Visible;

            windows.Show(second);

            visibleAtClose.ShouldBe(true);
            windows.MainForm.ShouldBe(second);
            first.IsDisposed.ShouldBeTrue();
            second.Bounds.ShouldBe(new Rectangle(40, 60, 500, 400));
        });
    }

    [Fact]
    public void ADialogIsSizedWhenItIsShownAndLiesOnTheScreen()
    {
        Sta.Run(() =>
        {
            using var form = new Form();
            form.FitToScreen(new Size(100_000, 100_000), new Size(90_000, 90_000));

            ControlTree.ShowInvisibly(form);

            Screen.FromControl(form).WorkingArea.Contains(form.Bounds).ShouldBeTrue();
        });
    }

    [Fact]
    public void FittingTheColumnsIsNotEnteredAgainWhenItResizesTheList()
    {
        Sta.Run(() =>
        {
            using var form = ControlTree.ShowInvisibly(new Form());
            using var list = new ListView { Size = new Size(200, 100) };
            form.Controls.Add(list);
            var calls = 0;
            list.KeepColumnsFitted(() =>
            {
                calls++;
                list.Width++;
            });

            list.Width = 300;

            calls.ShouldBe(1);
        });
    }
}

using Shouldly;
using Xunit;

namespace ZollAusfuhr.Desktop.Tests;

public sealed class SingleLineLabelTests
{
    [Fact]
    public void LongTextKeepsTheHeightOfOneLine()
    {
        Sta.Run(() =>
        {
            using var shortLabel = new SingleLineLabel { Text = "Konfiguration" };
            using var longLabel = new SingleLineLabel { Text = string.Join(' ', Enumerable.Repeat(@"\\server\ordner\unterordner", 40)) };

            longLabel.GetPreferredSize(new Size(200, 0)).Height.ShouldBe(shortLabel.GetPreferredSize(new Size(200, 0)).Height);
        });
    }
}

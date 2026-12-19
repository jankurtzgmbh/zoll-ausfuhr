using Shouldly;
using Xunit;
using ZollAusfuhr.Pdf.Fonts;

namespace ZollAusfuhr.Pdf.Tests.Fonts;

public sealed class InstalledFontSourceTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("fonts-").FullName;
    private readonly string second = Directory.CreateTempSubdirectory("fonts-").FullName;

    [Theory]
    [InlineData("Arial", "arial.ttf")]
    [InlineData("ArialMT", "arial.ttf")]
    [InlineData("Arial-BoldMT", "arialbd.ttf")]
    [InlineData("Arial,Bold", "arialbd.ttf")]
    [InlineData("Arial-ItalicMT", "ariali.ttf")]
    [InlineData("Arial-BoldItalicMT", "arialbi.ttf")]
    [InlineData("Calibri", "calibri.ttf")]
    [InlineData("Calibri-Bold", "calibrib.ttf")]
    [InlineData("Calibri-Light", "calibril.ttf")]
    [InlineData("SegoeUI", "segoeui.ttf")]
    [InlineData("Segoe UI Bold", "segoeuib.ttf")]
    [InlineData("Verdana-Bold", "verdanab.ttf")]
    [InlineData("Tahoma-Bold", "tahomabd.ttf")]
    [InlineData("Tahoma-Regular", "tahoma.ttf")]
    public void TheNameOfAKnownFamilyAndStyleGivesItsFile(string name, string file) =>
        InstalledFontSource.FileFor(name).ShouldBe(file);

    [Theory]
    [InlineData("Helvetica")]
    [InlineData("ArialNarrow")]
    [InlineData("Arial-Black")]
    [InlineData("Tahoma-Italic")]
    [InlineData("Calibri-Light-Bold")]
    [InlineData("TimesNewRomanPSMT")]
    [InlineData("")]
    public void AnUnknownFamilyOrStyleGivesNoFile(string name) =>
        InstalledFontSource.FileFor(name).ShouldBeNull();

    [Fact]
    public void TheSubsetTagIsIgnored()
    {
        File.WriteAllBytes(Path.Combine(folder, "arialbd.ttf"), [1, 2, 3]);
        var source = new InstalledFontSource([folder]);

        var found = source.Find("ABCDEF+Arial-BoldMT");

        found.ShouldNotBeNull();
        found.Name.ShouldBe("Arial-BoldMT");
        found.Program.ShouldBe([1, 2, 3]);
        source.Find("ABCDEF+Arial-BoldMT").ShouldBeSameAs(found);
    }

    [Fact]
    public void TheFoldersAreSearchedInOrderAndMissingOnesAreSkipped()
    {
        File.WriteAllBytes(Path.Combine(second, "calibri.ttf"), [9]);
        File.WriteAllBytes(Path.Combine(folder, "arial.ttf"), [1]);
        File.WriteAllBytes(Path.Combine(second, "arial.ttf"), [2]);
        var source = new InstalledFontSource([Path.Combine(folder, "missing"), folder, second, string.Empty]);

        source.Find("Arial")!.Program.ShouldBe([1]);
        source.Find("Calibri")!.Program.ShouldBe([9]);
        source.Find("Verdana").ShouldBeNull();
    }

    [Fact]
    public void AnEmptyFileIsNoFont()
    {
        File.WriteAllBytes(Path.Combine(folder, "arial.ttf"), []);

        new InstalledFontSource([folder]).Find("Arial").ShouldBeNull();
    }

    public void Dispose()
    {
        Directory.Delete(folder, true);
        Directory.Delete(second, true);
    }
}

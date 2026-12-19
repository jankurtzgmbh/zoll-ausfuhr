using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Tests.Documents;

public sealed class DocumentTextTests
{
    [Fact]
    public void TheSameTextWithAnotherFingerprintIsAnotherFile()
    {
        var first = Text("Rechnung") with { Fingerprint = "AA" };
        var second = Text("Rechnung") with { Fingerprint = "BB" };

        first.IsSameFileAs(second).ShouldBeFalse();
    }

    [Fact]
    public void TheSameFingerprintIsTheSameFile()
    {
        (Text("Rechnung") with { Fingerprint = "AA" }).IsSameFileAs(Text("Rechnung") with { Fingerprint = "AA" }).ShouldBeTrue();
    }

    [Fact]
    public void AFingerprintOnOneSideOnlyIsAnotherFile()
    {
        (Text("Rechnung") with { Fingerprint = "AA" }).IsSameFileAs(Text("Rechnung")).ShouldBeFalse();
    }

    [Fact]
    public void WithoutFingerprintsTheTextIsCompared()
    {
        Text("Rechnung").IsSameFileAs(Text("Rechnung")).ShouldBeTrue();
        Text("Rechnung").IsSameFileAs(Text("Gutschrift")).ShouldBeFalse();
    }

    private static DocumentText Text(string word) =>
        new([new TextPage(1, 595, 842, [new TextLine(100, [new TextWord(word, 50, 100, 100, 10)])])]);
}

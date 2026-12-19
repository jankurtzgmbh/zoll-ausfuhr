using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class GlyphMatcherTests
{
    [Fact]
    public void OverlappingTextIsSeparatedByTheOrderOfTheGlyphs()
    {
        // "12-XL" runs into "Wand", which starts at 20 while the number still goes on.
        var glyphs = Glyphs(0, 10, "12-XL").Concat(Glyphs(1, 20, "Wand")).ToList();

        var found = GlyphMatcher.Find(glyphs, new TextRemoval(1, 20, 40, 100, "Wand"), 0.5);

        string.Concat(found.Select(glyph => glyph.Text)).ShouldBe("Wand");
    }

    [Fact]
    public void TextPrintedTwiceOverItselfIsRemovedBothTimes()
    {
        var glyphs = Glyphs(0, 10, "0,00").Concat(Glyphs(1, 10.2, "0,00")).ToList();

        var found = GlyphMatcher.Find(glyphs, new TextRemoval(1, 10, 30, 100, "0,00"), 0.5);

        found.Count.ShouldBe(8);
    }

    [Fact]
    public void WhiteSpaceInsideTheTextIsIgnored()
    {
        var found = GlyphMatcher.Find([.. Glyphs(0, 10, "a b")], new TextRemoval(1, 10, 25, 100, "ab"), 0.5);

        found.Count.ShouldBe(3);
    }

    [Theory]
    [InlineData(10, 30, 100, "0,01")]
    [InlineData(10, 30, 103, "0,00")]
    [InlineData(40, 60, 100, "0,00")]
    [InlineData(10, 30, 100, "")]
    public void NothingIsFoundIfTextOrPlaceDiffer(double left, double right, double baseline, string text)
    {
        var found = GlyphMatcher.Find([.. Glyphs(0, 10, "0,00")], new TextRemoval(1, left, right, baseline, text), 0.5);

        found.ShouldBeEmpty();
    }

    private static IEnumerable<ShownGlyph> Glyphs(int operation, double left, string text) =>
        text.Select((character, i) => new ShownGlyph(operation, 0, i, 1, -500, left + (i * 5), left + (i * 5) + 5, 100, character.ToString(), "F1", character, 0.5));
}

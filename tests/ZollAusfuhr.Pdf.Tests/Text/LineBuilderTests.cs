using Shouldly;
using Xunit;
using ZollAusfuhr.Pdf.Text;

namespace ZollAusfuhr.Pdf.Tests.Text;

public sealed class LineBuilderTests
{
    private const double Size = 10;
    private const double CharWidth = 5;

    [Fact]
    public void SpacesSeparateWords()
    {
        var lines = LineBuilder.Build(Run("Menge 12 Stk", 40, 100), 3.0);

        lines.Count.ShouldBe(1);
        lines[0].Words.Select(word => word.Text).ShouldBe(["Menge", "12", "Stk"]);
        lines[0].Text.ShouldBe("Menge 12 Stk");
    }

    [Fact]
    public void WordKeepsPositionOfItsFirstAndLastCharacter()
    {
        var word = LineBuilder.Build(Run("Stk", 40, 100), 3.0)[0].Words[0];

        word.Left.ShouldBe(40);
        word.Right.ShouldBe(40 + (3 * CharWidth));
        word.Top.ShouldBe(100);
        word.FontSize.ShouldBe(Size);
    }

    [Fact]
    public void GapWiderThanShareOfFontSizeSeparatesWords()
    {
        // Positioned text without a space character, as written by report generators.
        var glyphs = Run("12", 40, 100).Concat(Run("Stk", 40 + (2 * CharWidth) + 1.6, 100));

        LineBuilder.Build(glyphs, 3.0)[0].Words.Select(word => word.Text).ShouldBe(["12", "Stk"]);
    }

    [Fact]
    public void SmallGapKeepsCharactersInOneWord()
    {
        var glyphs = Run("12", 40, 100).Concat(Run("34", 40 + (2 * CharWidth) + 1.4, 100));

        LineBuilder.Build(glyphs, 3.0)[0].Words.Select(word => word.Text).ShouldBe(["1234"]);
    }

    [Fact]
    public void OverlappingTextsStayIntact()
    {
        // The item number ends at 120, the description starts at 100: both must survive as words.
        var glyphs = Run("100101-000123-XL", 40, 100).Concat(Run("Wandregal", 100, 100));

        LineBuilder.Build(glyphs, 3.0)[0].Words.Select(word => word.Text).ShouldBe(["100101-000123-XL", "Wandregal"]);
    }

    [Fact]
    public void WordsAreOrderedFromLeftToRightWhateverTheStreamOrder()
    {
        var glyphs = Run("rechts", 300, 100).Concat(Run("links", 40, 100));

        LineBuilder.Build(glyphs, 3.0)[0].Text.ShouldBe("links rechts");
    }

    [Theory]
    [InlineData(3.0, 1)]
    [InlineData(3.1, 2)]
    public void WordsWithinToleranceShareALine(double offset, int expectedLines)
    {
        var glyphs = Run("oben", 40, 100).Concat(Run("unten", 300, 100 + offset));

        LineBuilder.Build(glyphs, 3.0).Count.ShouldBe(expectedLines);
    }

    [Fact]
    public void LinesAreOrderedFromTopToBottomAndDoNotDrift()
    {
        var glyphs = Run("c", 40, 105).Concat(Run("a", 40, 100)).Concat(Run("b", 40, 102.5));

        var lines = LineBuilder.Build(glyphs, 3.0);

        lines.Select(line => line.Text).ShouldBe(["a b", "c"]);
        lines.Select(line => line.Top).ShouldBe([100, 105]);
    }

    [Fact]
    public void PageWithoutTextHasNoLines()
    {
        LineBuilder.Build(Run("   ", 40, 100), 3.0).ShouldBeEmpty();
    }

    private static IEnumerable<Glyph> Run(string text, double left, double top) =>
        text.Select((character, index) => new Glyph(
            character.ToString(), left + (index * CharWidth), left + ((index + 1) * CharWidth), top, Size));
}

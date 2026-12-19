using System.Text;
using Shouldly;
using UglyToad.PdfPig.Core;
using Xunit;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class ContentStreamEditorTests
{
    private const double PageHeight = 800;
    private static readonly FixedWidthFont Font = new();

    public static TheoryData<string> Streams =>
    [
        "BT /F1 10 Tf 100 700 Td (Rohmasse 0,00 kg) Tj ET",
        "BT /F1 10 Tf 2 Tc 3 Tw 100 700 Td (Rohmasse 0,00 kg) Tj ET",
        "BT /F1 10 Tf 80 Tz 1 0 0 1 100 700 Tm [(Roh) -120 (masse 0,) 35.5 (00 kg)] TJ ET",
        "BT /F1 10 Tf 12 TL 100 712 Td (Kopf) Tj (Rohmasse 0,00 kg) ' ET",
        "BT /F1 10 Tf 12 TL 100 712 Td (Kopf) Tj 4 1 (Rohmasse 0,00 kg) \" (weiter) Tj ET",
        "q 2 0 0 2 0 0 cm BT /F1 5 Tf 50 350 Td 2 Ts (Rohmasse 0,00 kg) Tj ET Q",
        "BT /F1 10 Tf 100 700 Td <526F686D61737365> Tj ( 0,00 kg)Tj ET",
    ];

    [Theory]
    [MemberData(nameof(Streams))]
    public void RemovedGlyphsLeaveEveryOtherGlyphInPlace(string stream)
    {
        var content = Encoding.Latin1.GetBytes(stream);
        var operations = ContentStreamParser.Parse(content);
        var before = Glyphs(operations);
        var removed = before.Where(glyph => glyph.Text is "0" or ",").ToHashSet();
        removed.Count.ShouldBe(4);

        var edited = ContentStreamEditor.Remove(content, operations, removed);
        var after = Glyphs(ContentStreamParser.Parse(edited));

        var kept = before.Where(glyph => !removed.Contains(glyph)).ToList();
        after.Select(glyph => glyph.Text).ShouldBe(kept.Select(glyph => glyph.Text));
        after.Zip(kept).ShouldAllBe(pair => Math.Abs(pair.First.Left - pair.Second.Left) < 1e-6
            && Math.Abs(pair.First.Baseline - pair.Second.Baseline) < 1e-6);
    }

    [Fact]
    public void OnlyTheChangedOperationIsRewritten()
    {
        var content = Encoding.Latin1.GetBytes("q 0.5 g BT /F1 10 Tf 100 700 Td (ab) Tj 0 -12 Td (cd) Tj ET Q");
        var operations = ContentStreamParser.Parse(content);
        var removed = Glyphs(operations).Where(glyph => glyph.Text == "c").ToHashSet();

        var edited = Encoding.Latin1.GetString(ContentStreamEditor.Remove(content, operations, removed));

        edited.ShouldBe("q 0.5 g BT /F1 10 Tf 100 700 Td (ab) Tj 0 -12 Td\n[-500 <64> ] TJ ET Q");
    }

    [Fact]
    public void GlyphPositionsFollowTheTextState()
    {
        var content = Encoding.Latin1.GetBytes("BT /F1 10 Tf 1 Tc 100 700 Td (ai) Tj [(a) -1000 (b)] TJ ET");

        var glyphs = Glyphs(ContentStreamParser.Parse(content));

        // a: 5 pt + 1 Tc; i: 2.5 pt + 1 Tc; a: 5 + 1; then 10 pt adjustment.
        glyphs.Select(glyph => glyph.Left).ShouldBe([100, 106, 109.5, 125.5]);
        glyphs.ShouldAllBe(glyph => glyph.Baseline == PageHeight - 700);
    }

    [Fact]
    public void GlyphsOfAnUnknownFontHaveNoPositionUntilTheNextLine()
    {
        var content = Encoding.Latin1.GetBytes("BT /F9 10 Tf 100 700 Td (xx) Tj /F1 10 Tf (a) Tj 0 -12 Td (b) Tj ET");

        var glyphs = Glyphs(ContentStreamParser.Parse(content));

        glyphs.Select(glyph => glyph.Text).ShouldBe(["b"]);
        glyphs[0].Left.ShouldBe(100);
    }

    [Theory]
    [InlineData("BT /F1 10 Tf 3 Tr 100 700 Td (a) Tj ET", "render mode 3")]
    [InlineData("BT /F1 10 Tf 7 Tr 100 700 Td (a) Tj ET", "render mode 7")]
    [InlineData("BT /F1 10 Tf 1 Tr 100 700 Td (a) Tj ET", null)]
    [InlineData("q BT 3 Tr ET Q BT /F1 10 Tf 100 700 Td (a) Tj ET", null)]
    [InlineData("q 0 0 50 50 re W n BT /F1 10 Tf 100 700 Td (a) Tj ET Q", "outside the clipping path")]
    [InlineData("q 90 690 50 20 re W n BT /F1 10 Tf 100 700 Td (a) Tj ET Q", null)]
    [InlineData("q 90 690 50 20 re W n q 0 0 10 10 re W n Q BT /F1 10 Tf 100 700 Td (a) Tj ET Q", null)]
    [InlineData("q 0 0 m 200 0 l 200 50 l h W* n BT /F1 10 Tf 100 700 Td (a) Tj ET Q", "outside the clipping path")]
    [InlineData("/Clear gs BT /F1 10 Tf 100 700 Td (a) Tj ET", "fill opacity 0")]
    [InlineData("/Solid gs BT /F1 10 Tf 100 700 Td (a) Tj ET", null)]
    public void GlyphsThatAreReadButNotSeenAreMarked(string stream, string? hidden)
    {
        var operations = ContentStreamParser.Parse(Encoding.Latin1.GetBytes(stream));

        var glyph = TextLayout.Glyphs(operations, name => name == "F1" ? Font : null, TransformationMatrix.Identity, PageHeight, name => name == "Clear")
            .ShouldHaveSingleItem();

        glyph.Hidden.ShouldBe(hidden);
    }

    private static IReadOnlyList<ShownGlyph> Glyphs(IReadOnlyList<ContentOperation> operations) =>
        TextLayout.Glyphs(operations, name => name == "F1" ? Font : null, TransformationMatrix.Identity, PageHeight);
}

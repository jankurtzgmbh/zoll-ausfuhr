using System.Globalization;
using System.Text;
using Shouldly;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Tokens;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Ports;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Pdf.Tests.Verification;
using ZollAusfuhr.Pdf.Text;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Writing;

public sealed class HiddenTextTests
{
    [Theory]
    [InlineData("3 Tr", "render mode 3")]
    [InlineData("q 0 0 1 1 re W n", "outside the clipping path")]
    public void APageWithTextThatIsNotSeenIsNotCorrected(string state, string reason)
    {
        var word = CorrectionFixture.Read(CorrectionFixture.Standard()).Pages[0].Lines[0].Words[0];
        var bytes = WithExtraText(CorrectionFixture.Standard(), state, word);

        var result = Remove(bytes, new TextRemoval(1, word.Left, word.Right, word.Top, word.Text));

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.HiddenText);
        result.Error.Arguments.ShouldBe(["test.pdf", 1]);
        result.Error.Detail.ShouldNotBeNull().ShouldContain(reason);
    }

    [Fact]
    public void HiddenTextElsewhereOnThePageDoesNotStopTheCorrection()
    {
        var word = CorrectionFixture.Read(CorrectionFixture.Standard()).Pages[0].Lines[0].Words[0];
        var bytes = WithExtraText(CorrectionFixture.Standard(), "3 Tr", word, atWord: false);

        var result = Remove(bytes, new TextRemoval(1, word.Left, word.Right, word.Top, word.Text));

        result.IsSuccess.ShouldBeTrue(result.Error?.Detail);
    }

    [Fact]
    public void TheSameTextVisibleDoesNotStopTheCorrection()
    {
        var word = CorrectionFixture.Read(CorrectionFixture.Standard()).Pages[0].Lines[0].Words[0];
        var bytes = WithExtraText(CorrectionFixture.Standard(), "0 Tr", word);

        var result = Remove(bytes, new TextRemoval(1, word.Left, word.Right, word.Top, word.Text));

        result.IsSuccess.ShouldBeTrue(result.Error?.Detail);
    }

    [Theory]
    [InlineData("F1", "/F1")]
    [InlineData("F 1", "/F#201")]
    [InlineData("F(1)", "/F#281#29")]
    [InlineData("F/x", "/F#2Fx")]
    public void FontResourceNamesAreWrittenAsPdfNames(string name, string written)
    {
        PdfTextWriter.Name(name).ShouldBe(written);
    }

    private static Result<byte[]> Remove(byte[] bytes, TextRemoval removal) =>
        PdfTextWriter.Write(bytes, [removal], [], "test.pdf", new PdfReaderOptions());

    /// <summary>Appends to page 1 a glyph of its first font at the lower left corner, drawn in the given graphics state.</summary>
    private static byte[] WithExtraText(byte[] bytes, string state, TextWord word, bool atWord = true)
    {
        using var document = PdfDocument.Open(bytes);
        var references = PageObjects.References(document.Structure);
        var page = PageContent.Read(document, references, 1);
        var inWord = page.Glyphs.Where(g => g.Center >= word.Left && g.Center <= word.Right && Math.Abs(g.Baseline - word.Top) <= 0.5).ToList();
        var glyph = inWord[0];
        var code = new List<byte>();
        foreach (var shown in inWord.Where(g => g.Font == glyph.Font))
        {
            for (var i = 0; i < shown.ByteLength; i++)
            {
                code.Add((byte)(shown.Code >> (8 * (shown.ByteLength - 1 - i))));
            }
        }

        var x = atWord ? glyph.Left : 20;
        var y = atWord ? document.GetPage(1).Height - glyph.Baseline : 20;

        var balance = state.StartsWith('q') ? " Q" : string.Empty;
        var content = Encoding.ASCII.GetBytes(string.Create(
            CultureInfo.InvariantCulture, $"\n{state} BT {PdfTextWriter.Name(glyph.Font)} {word.FontSize} Tf 1 0 0 1 {x} {y} Tm <{Convert.ToHexString(code.ToArray())}> Tj ET{balance}\n"));
        var update = new IncrementalUpdate(bytes, document.Structure);
        var stream = update.Add(new StreamToken(new DictionaryToken(new Dictionary<NameToken, IToken> { [NameToken.Length] = new NumericToken(content.Length) }), content));
        page.Dictionary.TryGet(NameToken.Contents, out var contents);
        IToken[] parts = contents is ArrayToken array ? [.. array.Data, new IndirectReferenceToken(stream)] : [contents!, new IndirectReferenceToken(stream)];
        update.Replace(page.Reference, page.Dictionary.With(NameToken.Contents, new ArrayToken(parts)));
        return update.Write();
    }
}

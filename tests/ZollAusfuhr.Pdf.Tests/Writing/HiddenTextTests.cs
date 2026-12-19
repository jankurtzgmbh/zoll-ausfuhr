using System.Globalization;
using System.Text;
using Shouldly;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Tokens;
using Xunit;
using ZollAusfuhr.Application.Corrections;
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
        var bytes = WithExtraText(CorrectionFixture.Standard(), state);
        var word = CorrectionFixture.Read(CorrectionFixture.Standard()).Pages[0].Lines[0].Words[0];

        var result = Remove(bytes, new TextRemoval(1, word.Left, word.Right, word.Top, word.Text));

        result.Error!.MessageKey.ShouldBe(DocumentMessageKeys.HiddenText);
        result.Error.Arguments.ShouldBe(["test.pdf", 1]);
        result.Error.Detail.ShouldNotBeNull().ShouldContain(reason);
    }

    [Fact]
    public void TheSameTextVisibleDoesNotStopTheCorrection()
    {
        var bytes = WithExtraText(CorrectionFixture.Standard(), "0 Tr");
        var word = CorrectionFixture.Read(CorrectionFixture.Standard()).Pages[0].Lines[0].Words[0];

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
    private static byte[] WithExtraText(byte[] bytes, string state)
    {
        using var document = PdfDocument.Open(bytes);
        var references = PageObjects.References(document.Structure);
        var page = PageContent.Read(document, references, 1);
        var glyph = page.Glyphs[0];
        var code = new byte[glyph.ByteLength];
        for (var i = 0; i < code.Length; i++)
        {
            code[i] = (byte)(glyph.Code >> (8 * (code.Length - 1 - i)));
        }

        var balance = state.StartsWith('q') ? " Q" : string.Empty;
        var content = Encoding.ASCII.GetBytes(string.Create(
            CultureInfo.InvariantCulture, $"\n{state} BT {PdfTextWriter.Name(glyph.Font)} 8 Tf 1 0 0 1 20 20 Tm <{Convert.ToHexString(code)}> Tj ET{balance}\n"));
        var update = new IncrementalUpdate(bytes, document.Structure);
        var stream = update.Add(new StreamToken(new DictionaryToken(new Dictionary<NameToken, IToken> { [NameToken.Length] = new NumericToken(content.Length) }), content));
        page.Dictionary.TryGet(NameToken.Contents, out var contents);
        IToken[] parts = contents is ArrayToken array ? [.. array.Data, new IndirectReferenceToken(stream)] : [contents!, new IndirectReferenceToken(stream)];
        update.Replace(page.Reference, page.Dictionary.With(NameToken.Contents, new ArrayToken(parts)));
        return update.Write();
    }
}

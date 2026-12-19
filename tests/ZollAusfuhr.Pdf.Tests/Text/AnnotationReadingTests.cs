using Shouldly;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Tokens;
using Xunit;
using ZollAusfuhr.Pdf.Tests.Verification;
using ZollAusfuhr.Pdf.Writing;

namespace ZollAusfuhr.Pdf.Tests.Text;

public sealed class AnnotationReadingTests
{
    [Fact]
    public void ANoteBesideAPrintedLineIsReadAsPartOfThatLine()
    {
        var original = CorrectionFixture.Standard();
        var line = CorrectionFixture.Read(original).Pages[0].Lines.First(l => l.Words.Count > 2);
        var last = line.Words[^1];

        var text = CorrectionFixture.Read(WithNote(original, last.Right - 1, last.Top + 2, "12,5 kg"));

        text.Pages[0].Lines.ShouldContain(l => l.Text == line.Text + " 12,5 kg");
        text.Pages[0].Lines.Count.ShouldBe(CorrectionFixture.Read(original).Pages[0].Lines.Count);
    }

    [Fact]
    public void ANoteWithoutTextAddsNothing()
    {
        var original = CorrectionFixture.Standard();

        CorrectionFixture.Read(WithNote(original, 100, 300, " ")).Pages[0].Lines.Count
            .ShouldBe(CorrectionFixture.Read(original).Pages[0].Lines.Count);
    }

    /// <summary>Adds a free-text note to page 1; <paramref name="top"/> is the distance of the note's centre from the upper page edge.</summary>
    private static byte[] WithNote(byte[] bytes, double left, double top, string content)
    {
        using var document = PdfDocument.Open(bytes);
        var page = PageContent.Read(document, PageObjects.References(document.Structure), 1);
        var update = new IncrementalUpdate(bytes, document.Structure);
        var height = document.GetPage(1).Height;
        var bottom = height - top - 6;
        var note = update.Add(new DictionaryToken(new Dictionary<NameToken, IToken>
        {
            [NameToken.Type] = NameToken.Annot,
            [NameToken.Subtype] = NameToken.Create("FreeText"),
            [NameToken.Rect] = new ArrayToken([new NumericToken(left), new NumericToken(bottom), new NumericToken(left + 80), new NumericToken(bottom + 12)]),
            [NameToken.Contents] = new StringToken(content),
        }));
        update.Replace(page.Reference, page.Dictionary.With(NameToken.Create("Annots"), new ArrayToken([new IndirectReferenceToken(note)])));
        return update.Write();
    }
}

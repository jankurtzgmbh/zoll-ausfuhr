using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Corrections;
using ZollAusfuhr.Application.Documents;

namespace ZollAusfuhr.Application.Tests.Corrections;

public sealed class CorrectionOutcomeCheckTests
{
    private static readonly TextRemoval Removal = new(1, 400, 430, 300, "0,00");
    private static readonly TextInsertion Insertion = new(1, 400, 300, "12,50", 10, 400, 300);

    [Fact]
    public void ACorrectionThatReadsAsPlannedHasNoFindings()
    {
        var plan = Replace();

        var findings = CorrectionOutcomeCheck.Check(plan, Document(Page(Line(100, "Header", 50), Line(300, "Gross 0,00", 366))), Document(Page(Line(100, "Header", 50), Line(300, "Gross 12,50", 366))));

        findings.ShouldBeEmpty();
    }

    [Fact]
    public void NewTextThatIsNotReadAtItsPlaceIsReported()
    {
        var findings = CorrectionOutcomeCheck.Check(Replace(), Document(Page(Line(300, "0,00", 400))), Document(Page(Line(300, "12,00", 400))));

        findings.ShouldContain(finding => finding.Contains("\"12,50\"", StringComparison.Ordinal));
    }

    [Fact]
    public void RemovedTextThatIsStillThereIsReported()
    {
        var plan = new CorrectionPlan([new CorrectionStep(CorrectionKind.RemoveStatement, [Removal], [])], []);

        var findings = CorrectionOutcomeCheck.Check(plan, Document(Page(Line(300, "0,00", 400))), Document(Page(Line(300, "0,00", 400))));

        findings.ShouldHaveSingleItem().ShouldContain("still read");
    }

    [Fact]
    public void ALineThePlanDoesNotTouchMustReadAsBefore()
    {
        var before = Document(Page(Line(100, "Header", 50), Line(300, "0,00", 400)));
        var after = Document(Page(Line(100, "Heeder", 50), Line(300, "12,50", 400)));

        var findings = CorrectionOutcomeCheck.Check(Replace(), before, after);

        findings.ShouldContain(finding => finding.Contains("\"Header\"", StringComparison.Ordinal));
        findings.ShouldContain(finding => finding.Contains("\"Heeder\"", StringComparison.Ordinal));
    }

    [Fact]
    public void ALineNearTheChangeMayReadDifferently()
    {
        var before = Document(Page(Line(300, "0,00", 400), Line(302, "Note", 50)));
        var after = Document(Page(Line(300, "12,50", 400), Line(302, "Note", 50)));

        CorrectionOutcomeCheck.Check(Replace(), before, after).ShouldBeEmpty();
    }

    [Fact]
    public void ADifferentPageCountIsReported()
    {
        var findings = CorrectionOutcomeCheck.Check(Replace(), Document(Page(), Page()), Document(Page()));

        findings.ShouldHaveSingleItem().ShouldContain("pages");
    }

    [Fact]
    public void TextThatIsWrittenAgainAtTheSamePlaceIsNotReportedAsStillThere()
    {
        var same = new TextInsertion(1, 400, 300, "0,00 kg", 10, 400, 300);
        var plan = new CorrectionPlan([new CorrectionStep(CorrectionKind.TotalGrossMass, [Removal], [same])], []);

        CorrectionOutcomeCheck.Check(plan, Document(Page(Line(300, "0,00", 400))), Document(Page(Line(300, "0,00 kg", 400)))).ShouldBeEmpty();
    }

    [Fact]
    public void NewTextThatStandsRightOfItsPlaceIsReported()
    {
        var findings = CorrectionOutcomeCheck.Check(Replace(), Document(Page(Line(300, "0,00", 400))), Document(Page(Line(300, "12,50", 410))));

        findings.ShouldContain(finding => finding.Contains("\"12,50\" is not read", StringComparison.Ordinal));
    }

    [Fact]
    public void APartOfTheRemovedTextThatIsStillThereIsReported()
    {
        var removal = new TextRemoval(1, 400, 450, 300, "0,00 kg");
        var plan = new CorrectionPlan([new CorrectionStep(CorrectionKind.RemoveStatement, [removal], [])], []);

        var findings = CorrectionOutcomeCheck.Check(plan, Document(Page(Line(300, "0,00 kg", 400))), Document(Page(Line(300, "kg", 428))));

        findings.ShouldHaveSingleItem().ShouldContain("(\"kg\")");
    }

    [Fact]
    public void AWordOnTheLineOfAChangeMustReadAsBefore()
    {
        var before = Document(Page(Line(300, "Gross 0,00", 366)));
        var after = Document(Page(Line(300, "Grass 12,50", 366)));

        var findings = CorrectionOutcomeCheck.Check(Replace(), before, after);

        findings.ShouldContain(finding => finding.Contains("\"Gross\" near a change is no longer read", StringComparison.Ordinal));
        findings.ShouldContain(finding => finding.Contains("\"Grass\" near a change is new", StringComparison.Ordinal));
    }

    [Fact]
    public void AWordRightNextToTheNewTextMayMergeWithIt()
    {
        // "kg" stood 2 pt behind the old amount; the reader may join it to the new one.
        var before = Document(Page(new TextLine(300, [new TextWord("0,00", 400, 424, 300, 10), new TextWord("kg", 426, 438, 300, 10)])));
        var after = Document(Page(new TextLine(300, [new TextWord("12,50kg", 400, 442, 300, 10)])));

        CorrectionOutcomeCheck.Check(Replace(), before, after).ShouldBeEmpty();
    }

    private static CorrectionPlan Replace() => new([new CorrectionStep(CorrectionKind.TotalGrossMass, [Removal], [Insertion])], []);

    private static DocumentText Document(params TextPage[] pages) => new(pages);

    private static TextPage Page(params TextLine[] lines) => new(1, 595, 842, lines);

    /// <summary>A line of words starting at the given left edge; each word is 6 pt wide per character with 4 pt between words.</summary>
    private static TextLine Line(double top, string text, double left)
    {
        var words = new List<TextWord>();
        foreach (var word in text.Split(' '))
        {
            words.Add(new TextWord(word, left, left + (word.Length * 6), top, 10));
            left += (word.Length * 6) + 4;
        }

        return new TextLine(top, words);
    }
}

using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Declarations;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Export.ZAtlas.Tests.ExpDat;

public sealed class ExpDatWriterTests
{
    private static string Text(ExportDeclaration declaration) => new UTF8Encoding(false).GetString(ExpDatWriter.Write(declaration));

    [Fact]
    public void SampleDeclarationEqualsTheExpectedFile()
    {
        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Expected", "sample-declaration.xml")).ReplaceLineEndings("\n");

        Text(DeclarationFixtures.Sample()).ReplaceLineEndings("\n").ShouldBe(expected);
    }

    [Fact]
    public void SampleDeclarationMatchesTheSchema()
    {
        ExpDatSchema.Validate(ExpDatWriter.Write(DeclarationFixtures.Sample())).ShouldBeEmpty();
    }

    [Fact]
    public void FileHasNoByteOrderMark()
    {
        var bytes = ExpDatWriter.Write(DeclarationFixtures.Sample());

        bytes.Take(3).ShouldNotBe([0xEF, 0xBB, 0xBF]);
        Text(DeclarationFixtures.Sample()).ShouldStartWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
    }

    [Fact]
    public void ValuesAreEscapedAndControlCharactersAreDropped()
    {
        var declaration = DeclarationFixtures.Sample() with { IncotermPlace = "Bas\u0001el <&>" };

        var xml = Text(declaration);

        xml.ShouldContain("<ja10LbOrt>Basel &lt;&amp;&gt;</ja10LbOrt>");
        ExpDatSchema.Validate(ExpDatWriter.Write(declaration)).ShouldBeEmpty();
    }

    [Fact]
    public void EmptyOptionalValuesAreLeftOut()
    {
        var declaration = DeclarationFixtures.Sample() with { DeliveryNoteReference = string.Empty };

        var xml = Text(declaration);

        xml.ShouldNotContain("ja10ReferenceNumberUcr");
        ExpDatSchema.Validate(ExpDatWriter.Write(declaration)).ShouldBeEmpty();
    }

    [Fact]
    public void EveryInvoiceIsEnteredAsDocumentAtItemOne()
    {
        var xml = Text(DeclarationFixtures.Sample());

        xml.ShouldContain("<ja16Referenz>1001</ja16Referenz>");
        xml.ShouldContain("<ja16Referenz>1002</ja16Referenz>");
        xml.Split("<im86ExpDatUnterlagen>").Length.ShouldBe(3);
    }

    [Fact]
    public void FurtherItemsPointToTheMainPackageItem()
    {
        var xml = Text(DeclarationFixtures.Sample());

        xml.Split("<ja14HauptpackPos>1</ja14HauptpackPos>").Length.ShouldBe(3);
    }

    [Fact]
    public void NumbersUseTheInvariantCulture()
    {
        var previous = Thread.CurrentThread.CurrentCulture;
        Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            Text(DeclarationFixtures.Sample()).ShouldContain("<ja10GesamtRohmasse>207.400</ja10GesamtRohmasse>");
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void DeclarationWithoutItemsIsRejected()
    {
        var declaration = DeclarationFixtures.Sample() with { Items = [] };

        Should.Throw<InvalidOperationException>(() => ExpDatWriter.Write(declaration));
    }

    [Fact]
    public void FileNameContainsReferenceAndTime()
    {
        ExpDatFileName.For("071823-23112026", new DateTime(2027, 1, 5, 10, 35, 44)).ShouldBe("E_EXP_DAT_071823-23112026_20270105103544.xml");
        ExpDatFileName.For("A/B ..\\C", new DateTime(2027, 1, 5, 10, 35, 44)).ShouldBe("E_EXP_DAT_A_B____C_20270105103544.xml");
    }
}

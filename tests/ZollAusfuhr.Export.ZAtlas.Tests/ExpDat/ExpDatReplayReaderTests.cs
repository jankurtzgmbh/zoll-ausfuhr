using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Export.ZAtlas.Tests.ExpDat;

public sealed class ExpDatReplayReaderTests
{
    private static string Sample() => new UTF8Encoding(false).GetString(ExpDatWriter.Write(DeclarationFixtures.Sample()));

    [Fact]
    public void InputsAreReadFromTheFile()
    {
        var request = ExpDatReplayReader.Read(Sample()).Value;

        request.Reference.ShouldBe("1001");
        request.PresentationDate.ShouldBe(new DateOnly(2027, 1, 5));
        request.Packages.ShouldBe(31);
        request.GoodsLocationStreet.ShouldBe("Industriestrasse 5");
        request.GoodsLocationPostalCode.ShouldBe("12345");
        request.GoodsLocationCity.ShouldBe("Beispielstadt");
    }

    [Theory]
    [InlineData("<ja10GestAnfang>20270105080000</ja10GestAnfang>", "<ja10GestAnfang>morgen</ja10GestAnfang>")]
    [InlineData("<ja10LocGoodsAddCity>Beispielstadt</ja10LocGoodsAddCity>", "")]
    [InlineData("<vo01RefnrVorsystem>1001</vo01RefnrVorsystem>", "")]
    [InlineData("<ja14Anzahl>31</ja14Anzahl>", "<ja14Anzahl>viele</ja14Anzahl>")]
    public void MissingOrInvalidElementIsAnError(string original, string replacement)
    {
        var xml = Sample().Replace(original, replacement, StringComparison.Ordinal);
        xml.ShouldNotBe(Sample());

        ExpDatReplayReader.Read(xml).IsSuccess.ShouldBeFalse();
    }
}

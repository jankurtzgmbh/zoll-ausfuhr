using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Export.ZAtlas.Tests.ExpDat;

public sealed class ExpDatSchemaTests
{
    private static string Valid() => new UTF8Encoding(false).GetString(ExpDatWriter.Write(DeclarationFixtures.Sample()));

    private static IReadOnlyList<string> Check(string xml) => ExpDatSchema.Validate(Encoding.UTF8.GetBytes(xml));

    [Fact]
    public void ValidFileHasNoProblems() => Check(Valid()).ShouldBeEmpty();

    [Fact]
    public void MissingRequiredElementIsReported() =>
        Check(Valid().Replace("<ja10Bestimmungsland>CH</ja10Bestimmungsland>", string.Empty, StringComparison.Ordinal)).ShouldNotBeEmpty();

    [Fact]
    public void WrongElementOrderIsReported() =>
        Check(Valid().Replace("<ja10Container>0</ja10Container>", string.Empty, StringComparison.Ordinal)
            .Replace("<ja10GvArt>11</ja10GvArt>", "<ja10GvArt>11</ja10GvArt><ja10Container>0</ja10Container>", StringComparison.Ordinal)).ShouldNotBeEmpty();

    [Fact]
    public void BadCountryCodeIsReported() =>
        Check(Valid().Replace("<ja10EmpfLand>CH</ja10EmpfLand>", "<ja10EmpfLand>Schweiz</ja10EmpfLand>", StringComparison.Ordinal)).ShouldNotBeEmpty();

    [Fact]
    public void CommaAsDecimalSeparatorIsReported() =>
        Check(Valid().Replace("<ja10GvRechnungspreis>2398.00<", "<ja10GvRechnungspreis>2398,00<", StringComparison.Ordinal)).ShouldNotBeEmpty();

    [Fact]
    public void UnknownElementIsReported() =>
        Check(Valid().Replace("</ExpDatDataSet>", "<extra/></ExpDatDataSet>", StringComparison.Ordinal)).ShouldNotBeEmpty();

    [Fact]
    public void WrongVersionIsReported() =>
        Check(Valid().Replace("<version>V30</version>", "<version>V29</version>", StringComparison.Ordinal)).ShouldNotBeEmpty();

    [Fact]
    public void DocumentTypeDeclarationIsRefused() =>
        Check("<?xml version=\"1.0\"?><!DOCTYPE x [<!ENTITY e SYSTEM \"file:///etc/passwd\">]><ExpDatDataSet>&e;</ExpDatDataSet>").ShouldNotBeEmpty();

    [Fact]
    public void MalformedXmlIsReported() => Check("<ExpDatDataSet>").ShouldNotBeEmpty();
}

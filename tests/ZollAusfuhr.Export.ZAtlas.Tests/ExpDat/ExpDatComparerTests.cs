using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Export.ZAtlas.ExpDat;

namespace ZollAusfuhr.Export.ZAtlas.Tests.ExpDat;

public sealed class ExpDatComparerTests
{
    private static string Sample() => new UTF8Encoding(false).GetString(ExpDatWriter.Write(DeclarationFixtures.Sample()));

    private static IReadOnlyList<ExpDatDifference> Compare(string expected, string actual, params string[] ignored) =>
        ExpDatComparer.Compare(expected, actual, ignored.ToHashSet(StringComparer.Ordinal)).Value;

    [Fact]
    public void IdenticalFilesHaveNoDifferences() => Compare(Sample(), Sample()).ShouldBeEmpty();

    [Fact]
    public void FormattingAndEmptyElementsDoNotCount()
    {
        var compact = Sample().Replace("\t", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal);
        var withEmptyField = Sample().Replace("<ja10ReferenceNumberUcr>DN-1, DN-2</ja10ReferenceNumberUcr>", "<ja10ReferenceNumberUcr>DN-1, DN-2</ja10ReferenceNumberUcr><ja10Leer/>", StringComparison.Ordinal);

        Compare(Sample(), compact).ShouldBeEmpty();
        Compare(Sample(), withEmptyField).ShouldBeEmpty();
    }

    [Fact]
    public void NumbersAreComparedByValue() =>
        Compare(Sample(), Sample().Replace("<ja10GvRechnungspreis>2398.00<", "<ja10GvRechnungspreis>2398<", StringComparison.Ordinal)).ShouldBeEmpty();

    [Fact]
    public void CommodityCodesAreTextAndKeepTheirLeadingZero()
    {
        var sample = Sample();
        // Only the first item's code is changed, so that one difference remains.
        var actual = ReplaceFirst(sample, "<ja12WarenNrKn8>", "<ja12WarenNrKn8>0");

        Compare(sample, actual).ShouldHaveSingleItem().Path.ShouldEndWith("/ja12WarenNrKn8");
    }

    [Fact]
    public void FurtherDocumentOfAnotherTypeIsNotAnIntendedDeviation()
    {
        // The second document is of type N935 instead of N380: it is a difference, not the intended further invoice number.
        var current = Sample();
        var oldXml = RemoveSecondDocument(current);
        var actual = ReplaceSecond(current, "<ja16Typ>N380</ja16Typ>", "<ja16Typ>N935</ja16Typ>");

        Compare(oldXml, actual).ShouldNotBeEmpty();
        Compare(oldXml, actual).ShouldAllBe(difference => difference.DeviationCode == null);
    }

    private static string ReplaceFirst(string text, string search, string replacement)
    {
        var index = text.IndexOf(search, StringComparison.Ordinal);
        return text.Remove(index, search.Length).Insert(index, replacement);
    }

    private static string ReplaceSecond(string text, string search, string replacement)
    {
        var first = text.IndexOf(search, StringComparison.Ordinal);
        var second = text.IndexOf(search, first + search.Length, StringComparison.Ordinal);
        return text.Remove(second, search.Length).Insert(second, replacement);
    }

    [Fact]
    public void ChangedValueIsReportedWithItsPath()
    {
        var actual = Sample().Replace("<ja10Bestimmungsland>CH<", "<ja10Bestimmungsland>NO<", StringComparison.Ordinal);

        var difference = Compare(Sample(), actual).ShouldHaveSingleItem();

        difference.Path.ShouldBe("ExpDatDataSet/ExpDatKopfListe/im80ExpDatKopf[1]/ja10Bestimmungsland");
        difference.Kind.ShouldBe(ExpDatDifferenceKind.Changed);
        (difference.Expected, difference.Actual).ShouldBe(("CH", "NO"));
        difference.IsIntended.ShouldBeFalse();
    }

    [Fact]
    public void ItemsAreNumberedInThePath()
    {
        var actual = WithItemTwoGrossMass("5.000");

        Compare(Sample(), actual).ShouldHaveSingleItem().Path.ShouldEndWith("/im81ExpDatPos[2]/ja12Rohmasse");
    }

    [Fact]
    public void MissingAndAdditionalElementsAreReported()
    {
        var withoutPhone = Sample().Replace("<ja10AnmeldAnsprFon>0123456789</ja10AnmeldAnsprFon>", string.Empty, StringComparison.Ordinal);

        Compare(Sample(), withoutPhone).ShouldHaveSingleItem().Kind.ShouldBe(ExpDatDifferenceKind.MissingInActual);
        Compare(withoutPhone, Sample()).ShouldHaveSingleItem().Kind.ShouldBe(ExpDatDifferenceKind.OnlyInActual);
    }

    [Fact]
    public void IgnoredElementsAreLeftOut()
    {
        var actual = Sample().Replace("<vo01BezugNr>1001<", "<vo01BezugNr>9999<", StringComparison.Ordinal);

        Compare(Sample(), actual).Count.ShouldBe(1);
        Compare(Sample(), actual, "vo01BezugNr").ShouldBeEmpty();
    }

    [Fact]
    public void FurtherInvoiceNumbersAtItemOneAreAnIntendedDeviation()
    {
        // 1.0.3 entered only the first invoice number.
        var current = Sample();
        var oldXml = RemoveSecondDocument(current);

        var differences = Compare(oldXml, current);

        differences.ShouldNotBeEmpty();
        differences.ShouldAllBe(difference => difference.DeviationCode == ExpDatDeviations.AllInvoiceNumbers && difference.Kind == ExpDatDifferenceKind.OnlyInActual);
    }

    [Fact]
    public void GrossMassOfZeroInTheOldFileIsAnIntendedDeviation()
    {
        var old = Sample()
            .Replace("<ja10GesamtRohmasse>207.400<", "<ja10GesamtRohmasse>0.000<", StringComparison.Ordinal)
            .Replace("<ja12Rohmasse>207.400<", "<ja12Rohmasse>0.000<", StringComparison.Ordinal);

        var differences = Compare(old, Sample());

        differences.Count.ShouldBe(2);
        differences.ShouldAllBe(difference => difference.DeviationCode == ExpDatDeviations.GrossMassFallback);
    }

    [Fact]
    public void NewGrossMassBelowTheNetMassIsNotExplained()
    {
        // The new file declares a gross mass that cannot be right: the kind of difference is decided, the value is not plausible.
        var old = Sample()
            .Replace("<ja10GesamtRohmasse>207.400<", "<ja10GesamtRohmasse>0.000<", StringComparison.Ordinal)
            .Replace("<ja12Rohmasse>207.400<", "<ja12Rohmasse>0.000<", StringComparison.Ordinal);
        var actual = Sample()
            .Replace("<ja10GesamtRohmasse>207.400<", "<ja10GesamtRohmasse>1.000<", StringComparison.Ordinal)
            .Replace("<ja12Rohmasse>207.400<", "<ja12Rohmasse>1.000<", StringComparison.Ordinal);

        Compare(old, actual).ShouldAllBe(difference => !difference.IsIntended);
    }

    [Fact]
    public void NewGrossMassOfHeaderAndItemOneThatDifferAreNotExplained()
    {
        var old = Sample()
            .Replace("<ja10GesamtRohmasse>207.400<", "<ja10GesamtRohmasse>0.000<", StringComparison.Ordinal)
            .Replace("<ja12Rohmasse>207.400<", "<ja12Rohmasse>0.000<", StringComparison.Ordinal);
        var actual = Sample().Replace("<ja12Rohmasse>207.400<", "<ja12Rohmasse>300.000<", StringComparison.Ordinal);

        Compare(old, actual).ShouldAllBe(difference => !difference.IsIntended);
    }

    [Fact]
    public void FurtherInvoiceNumbersThatRepeatAreNotExplained()
    {
        var current = Sample();
        var oldXml = RemoveSecondDocument(current);
        var repeated = current.Replace("<ja16Referenz>1002<", "<ja16Referenz>1001<", StringComparison.Ordinal);

        Compare(oldXml, repeated).ShouldAllBe(difference => !difference.IsIntended);
    }

    [Fact]
    public void FurtherInvoiceDocumentWithoutAReferenceIsNotExplained()
    {
        // The comparer drops the empty element; the document itself (N380) must still be noticed.
        var current = Sample();
        var oldXml = RemoveSecondDocument(current);
        var empty = current.Replace("<ja16Referenz>1002</ja16Referenz>", "<ja16Referenz></ja16Referenz>", StringComparison.Ordinal);

        Compare(oldXml, empty).Where(difference => difference.DeviationCode == ExpDatDeviations.AllInvoiceNumbers).ShouldBeEmpty();
        Compare(oldXml, empty).ShouldNotBeEmpty();
    }

    [Fact]
    public void FurtherInvoiceDocumentsAmongThemOneWithoutAReferenceAreNotExplained()
    {
        // Three documents N380: 1001, empty, 1003. The two present references are valid and differ, but the empty one must not go unnoticed.
        var current = Sample();
        var oldXml = RemoveSecondDocument(current);
        var start = current.IndexOf("<im86ExpDatUnterlagen>", current.IndexOf("</im86ExpDatUnterlagen>", StringComparison.Ordinal), StringComparison.Ordinal);
        var end = current.IndexOf("</im86ExpDatUnterlagen>", start, StringComparison.Ordinal) + "</im86ExpDatUnterlagen>".Length;
        var second = current[start..end];
        var withThree = current.Insert(end, second.Replace("1002", "", StringComparison.Ordinal)).Insert(end, second.Replace("1002", "1003", StringComparison.Ordinal));

        Compare(oldXml, withThree).Where(difference => difference.DeviationCode == ExpDatDeviations.AllInvoiceNumbers).ShouldBeEmpty();
    }

    [Fact]
    public void NewGrossMassWithAnUnreadableNetMassIsNotExplained()
    {
        var old = Sample()
            .Replace("<ja10GesamtRohmasse>207.400<", "<ja10GesamtRohmasse>0.000<", StringComparison.Ordinal)
            .Replace("<ja12Rohmasse>207.400<", "<ja12Rohmasse>0.000<", StringComparison.Ordinal);
        var actual = Sample().Replace("<ja12Eigenmasse>109.000<", "<ja12Eigenmasse>abc<", StringComparison.Ordinal);

        Compare(old, actual).Where(difference => difference.DeviationCode == ExpDatDeviations.GrossMassFallback).ShouldBeEmpty();
    }

    [Fact]
    public void GrossMassOfZeroAtFurtherItemsIsNotExplained()
    {
        var old = WithItemTwoGrossMass("5.000");

        Compare(Sample(), old).ShouldHaveSingleItem().IsIntended.ShouldBeFalse();
        Compare(old, Sample()).ShouldHaveSingleItem().IsIntended.ShouldBeFalse();
    }

    [Theory]
    [InlineData("not xml")]
    [InlineData("<a><b></a>")]
    [InlineData("<!DOCTYPE a [<!ENTITY x \"y\">]><a>&x;</a>")]
    public void UnreadableFileIsAnError(string xml)
    {
        ExpDatComparer.Compare(xml, Sample()).IsSuccess.ShouldBeFalse();
        ExpDatComparer.Compare(Sample(), xml).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public void ReferenceIsReadFromTheFile()
    {
        ExpDatComparer.ReferenceOf(Sample()).Value.ShouldBe("1001");
        ExpDatComparer.ReferenceOf("<a/>").IsSuccess.ShouldBeFalse();
    }

    // The sample has a gross mass of 0.000 at item 2 (the mass is at item 1).
    private static string WithItemTwoGrossMass(string mass) =>
        System.Text.RegularExpressions.Regex.Replace(Sample(), @"<ja12Rohmasse>0\.000</ja12Rohmasse>(\s*<ja12Eigenmasse>109\.000)", $"<ja12Rohmasse>{mass}</ja12Rohmasse>$1");

    // Removes the second invoice number (document entry 2 at item 1) from a file written by the writer.
    private static string RemoveSecondDocument(string xml)
    {
        var start = xml.IndexOf("<im86ExpDatUnterlagen>", xml.IndexOf("</im86ExpDatUnterlagen>", StringComparison.Ordinal), StringComparison.Ordinal);
        var end = xml.IndexOf("</im86ExpDatUnterlagen>", start, StringComparison.Ordinal) + "</im86ExpDatUnterlagen>".Length;
        return xml.Remove(start, end - start);
    }
}

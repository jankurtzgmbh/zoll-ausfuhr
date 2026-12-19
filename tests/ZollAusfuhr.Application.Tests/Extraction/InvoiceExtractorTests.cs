using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Documents;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Application.Validation;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Application.Tests.Extraction;

public sealed class InvoiceExtractorTests
{
    [Fact]
    public void ReadsHeaderItemsTotalsAndStatement()
    {
        var text = new TextBuilder().Header().Item(160, "1").Totals(240).Build();

        var document = Extract(text);

        document.Issues.ShouldBeEmpty();
        var extracted = document.Invoices.ShouldHaveSingleItem();
        var invoice = extracted.Invoice;
        invoice.Number.Value.ShouldBe("1001");
        invoice.DeliveryNoteNumber.ShouldBe("DN-7");
        invoice.Date.ShouldBe(new DateOnly(2027, 2, 5));
        invoice.Incoterm!.Value.ShouldBe("DAP");
        invoice.TotalValue!.Amount.ShouldBe(1234.50m);
        invoice.TotalGrossMass!.Kilograms.ShouldBe(4m);
        invoice.TotalNetMass!.Kilograms.ShouldBe(3m);
        invoice.GrossMassIncludingLoadCarriers!.Kilograms.ShouldBe(24m);
        invoice.Packages.ShouldBe(2);
        invoice.Importer!.Name.ShouldBe("Sample Trading Ltd");
        invoice.Importer.Street.ShouldBe("1 Example Road");
        invoice.Importer.Country!.Value.ShouldBe("CH");
        invoice.DeliveryAddress.ShouldBeNull();
        extracted.PrintedPreferenceStatement.ShouldBe("The exporter declares preferential origin.");

        var item = invoice.Items.ShouldHaveSingleItem();
        item.Position.ShouldBe("1");
        item.ItemNumber.ShouldBe("A-1");
        item.Description.ShouldBe("Oak shelf oiled");
        item.Quantity!.Amount.ShouldBe(2m);
        item.Value!.Amount.ShouldBe(1234.50m);
        item.NetMass!.Kilograms.ShouldBe(3.00m);
        item.GrossMass!.Kilograms.ShouldBe(4.00m);
        item.HsCode!.Value.ShouldBe("94036090");
        item.Origin!.Value.ShouldBe("DE");
        item.FederalStateOfOrigin!.Value.ShouldBe("06");
        item.PreferenceMark.ShouldBe(PreferenceMark.Preferential);
    }

    [Fact]
    public void SourceOfAValueCoversExactlyItsWords()
    {
        var sources = Extract(new TextBuilder().Header().Item(160, "1").Totals(240).Build()).Invoices[0].Sources;

        // "2 pcs 1.234,50 EUR 94036090" starts at 250: "2" is 5 wide, "pcs" 15, each followed by 3 points.
        var value = sources.Single(source => source.Field == "items[0].value");
        value.ShouldBe(new ValueSource("items[0].value", 1, 276, 316, 160, "1.234,50"));
        sources.Single(source => source.Field == "items[0].netMass").Top.ShouldBe(184);
        sources.Single(source => source.Field == "items[0].preferenceMark").Text.ShouldBe("EU");
        sources.Where(source => source.Field == InvoiceFieldNames.PreferenceStatement).Select(source => source.Top).ShouldBe([264, 276]);
        sources.Where(source => source.Field == InvoiceFieldNames.PreferenceStatement).ShouldAllBe(source => source.Left == 300);
    }

    [Fact]
    public void DocumentWithoutInvoiceStartIsAnError()
    {
        var result = InvoiceExtractor.Extract(new TextBuilder().Add(40, 50, "Offer 7").Build(), TestLayout.Profile, TestLayout.Settings);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Kind.ShouldBe(ErrorKind.NotFound);
        result.Error.MessageKey.ShouldBe(ExtractionMessageKeys.NoInvoiceFound);
        result.Error.Arguments.ShouldBe(["test-layout"]);
    }

    [Fact]
    public void InvalidFreightPatternIsAnError()
    {
        var settings = TestLayout.Settings with { FreightItemPattern = "(" };

        var result = InvoiceExtractor.Extract(new TextBuilder().Header().Build(), TestLayout.Profile, settings);

        result.Error!.MessageKey.ShouldBe(ExtractionMessageKeys.PatternInvalid);
        result.Error.Kind.ShouldBe(ErrorKind.Invalid);
    }

    [Fact]
    public void PatternThatNeverFinishesIsStoppedAndReported()
    {
        var profile = TestLayout.Profile with { IgnorePatterns = ["^(a+)+$"] };
        var text = new TextBuilder().Header().Add(40, 20, new string('a', 60) + "!").Build();

        var result = InvoiceExtractor.Extract(text, profile, TestLayout.Settings);

        result.Error!.MessageKey.ShouldBe(ExtractionMessageKeys.PatternTimeout);
    }

    [Fact]
    public void InvoiceWithoutNumberIsSkippedAndReported()
    {
        var text = new TextBuilder().Add(40, 50, "Invoice copy").NextPage().Header("2002").Build();

        var document = Extract(text);

        document.Invoices.ShouldHaveSingleItem().Invoice.Number.Value.ShouldBe("2002");
        var issue = document.Issues.ShouldHaveSingleItem();
        issue.Code.ShouldBe("EXT002");
        issue.Severity.ShouldBe(Severity.Error);
        issue.Field.ShouldBe("skippedInvoices[0].number");
        issue.Arguments.ShouldBe([1]);
    }

    [Fact]
    public void FindingsOfASkippedInvoiceDoNotBelongToTheNextInvoice()
    {
        var text = new TextBuilder().Header("1001").NextPage()
            .Add(40, 50, "Invoice copy").NextPage()
            .Header("1003").Build();

        var document = Extract(text);

        document.Invoices.Select(extracted => extracted.Invoice.Number.Value).ShouldBe(["1001", "1003"]);
        var issue = document.Issues.ShouldHaveSingleItem();
        issue.Code.ShouldBe("EXT002");
        // The index of the finding must not point at an invoice that was read (here: the third one has index 1).
        issue.Field.ShouldBe("skippedInvoices[1].number");
        InvoiceValidator.StatusOf(document.Issues, 1).ShouldBe(InvoiceStatus.Ready);
    }

    [Theory]
    [InlineData("Date: 31.02.2027", "invoices[0].date", "31.02.2027")]
    [InlineData("Terms: DAPX", "invoices[0].incoterm", "DAPX")]
    [InlineData("Total: 1.23,4", "invoices[0].totalValue", "1.23,4")]
    [InlineData("Total: 12,3,4", "invoices[0].totalValue", "12,3,4")]
    [InlineData("Gross: -4,00", "invoices[0].totalGrossMass", "-4,00")]
    [InlineData("Packages: two", "invoices[0].packages", "two")]
    public void TextThatIsNotAValidValueIsReportedAndLeftEmpty(string line, string field, string printed)
    {
        var text = new TextBuilder().Add(40, 50, "Invoice 1001").Add(40, 300, line).Build();

        var document = Extract(text);

        var issue = document.Issues.ShouldHaveSingleItem();
        issue.Code.ShouldBe("EXT001");
        issue.Field.ShouldBe(field);
        issue.Arguments.ShouldBe([printed]);
        var invoice = document.Invoices[0].Invoice;
        new object?[] { invoice.Date, invoice.Incoterm, invoice.TotalValue, invoice.TotalGrossMass, invoice.Packages }.ShouldAllBe(value => value == null);
        document.Invoices[0].Sources.ShouldNotContain(source => field.EndsWith(source.Field, StringComparison.Ordinal));
    }

    [Fact]
    public void UnreadableValuesInARowKeepTheItem()
    {
        var text = new TextBuilder().Header()
            .Add(40, 160, "1 A-1 Oak shelf 2,5,1 pcs 1.2.3 EUR 1234")
            .Build();

        var document = Extract(text);

        var item = document.Invoices[0].Invoice.Items.ShouldHaveSingleItem();
        item.Quantity.ShouldBeNull();
        item.Value.ShouldBeNull();
        item.HsCode.ShouldBeNull();
        document.Issues.Select(issue => issue.Field).ShouldBe(
            ["invoices[0].items[0].quantity", "invoices[0].items[0].value", "invoices[0].items[0].hsCode"]);
        document.Issues.ShouldAllBe(issue => issue.Code == "EXT001");
    }

    [Fact]
    public void LineAtRowStartThatIsNoRowIsReported()
    {
        var text = new TextBuilder().Header().Item(160, "1").Add(40, 225, "2 A-2 Oak shelf without numbers").Totals(240).Build();

        var document = Extract(text);

        document.Invoices[0].Invoice.Items.Count.ShouldBe(1);
        var issue = document.Issues.ShouldHaveSingleItem();
        issue.Code.ShouldBe("EXT003");
        issue.Field.ShouldBe("invoices[0].items");
        issue.Arguments.ShouldBe([1, "2 A-2 Oak shelf without numbers"]);
    }

    [Fact]
    public void SetHeadingWithItsTextIsNoItemAndItsComponentsAre()
    {
        var text = new TextBuilder().Header().Item(160, "1")
            .Add(40, 225, "2 S-2 Oak set of two,")
            .Add(100, 237, "consisting of:")
            .Item(250, "2-1")
            .Item(310, "2-2")
            .Totals(380).Build();

        var document = Extract(text, WithSetHeading());

        document.Issues.ShouldBeEmpty();
        var items = document.Invoices[0].Invoice.Items;
        items.Select(item => item.Position).ShouldBe(["1", "2-1", "2-2"]);
        // The text below the heading does not join the item above it.
        items[0].Description.ShouldNotContain("consisting");
        items[0].Description.ShouldBe("Oak shelf oiled");
    }

    [Fact]
    public void SetHeadingWithoutComponentsIsReportedAndNotSkippedSilently()
    {
        var text = new TextBuilder().Header().Item(160, "1")
            .Add(40, 225, "2 S-2 Oak set of two,")
            .Item(250, "3")
            .Add(40, 310, "4 S-4 Oak set of three,")
            .Totals(340).Build();

        var document = Extract(text, WithSetHeading());

        document.Invoices[0].Invoice.Items.Select(item => item.Position).ShouldBe(["1", "3"]);
        document.Issues.Select(issue => issue.Code).ShouldBe(["EXT003", "EXT003"]);
        document.Issues.Select(issue => issue.Arguments[1]).ShouldBe(["2 S-2 Oak set of two,", "4 S-4 Oak set of three,"]);
    }

    [Fact]
    public void WithoutASetHeadingPatternTheHeadingIsReported()
    {
        var text = new TextBuilder().Header().Item(160, "1").Add(40, 225, "2 S-2 Oak set of two,").Item(250, "2-1").Totals(320).Build();

        Extract(text, WithSetHeading() with { ItemTable = WithSetHeading().ItemTable with { SetHeaderPattern = string.Empty } })
            .Issues.Select(issue => issue.Arguments[1]).ShouldContain("2 S-2 Oak set of two,");
    }

    [Fact]
    public void LineBetweenRowStartAndContinuationColumnIsReported()
    {
        var text = new TextBuilder().Header().Item(160, "1").Add(65, 225, "stray text").Build();

        Extract(text).Issues.ShouldHaveSingleItem().Code.ShouldBe("EXT003");
    }

    [Theory]
    [InlineData("DE/08", "DE", "08")]
    [InlineData("de / 06", "DE", "06")]
    [InlineData("AT", "AT", null)]
    [InlineData("Österreich", "AT", null)]
    [InlineData("OESTERREICH", "AT", null)]
    [InlineData("Deutschland (Baden-Württemberg)", "DE", "08")]
    [InlineData("China", "CN", null)]
    public void OriginIsReadInAllNotations(string printed, string country, string? state)
    {
        var document = Extract(new TextBuilder().Header().Item(160, "1", printed).Build());

        document.Issues.ShouldBeEmpty();
        var item = document.Invoices[0].Invoice.Items[0];
        item.Origin!.Value.ShouldBe(country);
        item.FederalStateOfOrigin?.Value.ShouldBe(state);
    }

    [Theory]
    [InlineData("Atlantis", null, null)]
    [InlineData("DE/99", "DE", null)]
    [InlineData("Deutschland (Nirgendwo)", "DE", null)]
    [InlineData("Atlantis (Hessen)", null, "06")]
    public void UnknownOriginIsReportedAndKnownPartsAreKept(string printed, string? country, string? state)
    {
        var document = Extract(new TextBuilder().Header().Item(160, "1", printed).Build());

        var issue = document.Issues.ShouldHaveSingleItem();
        issue.Code.ShouldBe("EXT004");
        issue.Field.ShouldBe("invoices[0].items[0].origin");
        issue.Arguments.ShouldBe([printed]);
        var item = document.Invoices[0].Invoice.Items[0];
        item.Origin?.Value.ShouldBe(country);
        item.FederalStateOfOrigin?.Value.ShouldBe(state);
    }

    [Fact]
    public void OriginPrintedOnTwoLinesIsJoined()
    {
        var text = new TextBuilder().Header().Item(160, "1", "Deutschland").Add(420, 202, "(Hessen)").Build();

        var item = Extract(text).Invoices[0].Invoice.Items[0];

        item.Origin!.Value.ShouldBe("DE");
        item.FederalStateOfOrigin!.Value.ShouldBe("06");
    }

    [Fact]
    public void ItemWithOnlyOneWeightLineHasNoLineWeight()
    {
        var text = new TextBuilder().Header()
            .Add(40, 160, "1 A-1 Oak shelf 2 pcs 10,00 EUR")
            .Add(250, 172, "1.50 kg 2.00 kg")
            .Build();

        var document = Extract(text);

        var item = document.Invoices[0].Invoice.Items[0];
        item.NetMass.ShouldBeNull();
        item.GrossMass.ShouldBeNull();
        item.HsCode.ShouldBeNull();
        item.Origin.ShouldBeNull();
        item.PreferenceMark.ShouldBe(PreferenceMark.Unspecified);
        document.Issues.ShouldBeEmpty();
    }

    [Fact]
    public void UnreadableWeightIsReported()
    {
        var text = new TextBuilder().Header()
            .Add(40, 160, "1 A-1 Oak shelf 2 pcs 10,00 EUR")
            .Add(250, 172, "1.50 kg 2.00 kg")
            .Add(250, 184, "3.0.0 kg 4.00 kg")
            .Build();

        var document = Extract(text);

        document.Issues.ShouldHaveSingleItem().Field.ShouldBe("invoices[0].items[0].netMass");
        document.Invoices[0].Invoice.Items[0].NetMass.ShouldBeNull();
        document.Invoices[0].Invoice.Items[0].GrossMass!.Kilograms.ShouldBe(4m);
    }

    [Fact]
    public void FreightRowsAreSummedAndAreNoItems()
    {
        var text = new TextBuilder().Header()
            .Item(160, "1")
            .Add(40, 220, "2 FREIGHT Transport 1 pcs 80,00 EUR")
            .Add(100, 232, "by road")
            .Add(40, 244, "3 X-9 FREIGHT surcharge 1 pcs 5,50 EUR")
            .Build();

        var extracted = Extract(text).Invoices[0];

        extracted.Invoice.Items.Count.ShouldBe(1);
        extracted.Invoice.Freight!.Amount.ShouldBe(85.50m);
        extracted.Sources.Count(source => source.Field == InvoiceFieldNames.Freight).ShouldBe(2);
    }

    [Fact]
    public void FreightInAnotherCurrencyIsNotAddedButReported()
    {
        var text = new TextBuilder().Header()
            .Add(40, 160, "1 FREIGHT Transport 1 pcs 80,00 EUR")
            .Add(40, 172, "2 FREIGHT Transport 1 pcs 20,00 CHF")
            .Build();

        var document = Extract(text);

        document.Invoices[0].Invoice.Freight!.Amount.ShouldBe(80m);
        var issue = document.Issues.ShouldHaveSingleItem();
        issue.Field.ShouldBe("invoices[0].freight");
        issue.Arguments.ShouldBe(["20,00 CHF"]);
    }

    [Fact]
    public void WithoutFreightPatternEveryRowIsAnItem()
    {
        var text = new TextBuilder().Header().Add(40, 160, "1 FREIGHT Transport 1 pcs 80,00 EUR").Build();

        var invoice = InvoiceExtractor.Extract(text, TestLayout.Profile, TestLayout.Settings with { FreightItemPattern = string.Empty })
            .Value.Invoices[0].Invoice;

        invoice.Items.Count.ShouldBe(1);
        invoice.Freight.ShouldBeNull();
    }

    [Theory]
    [InlineData("10,00 €", "EUR", 10)]
    [InlineData("10,00 USD", "USD", 10)]
    [InlineData("10,00", "CHF", 10)]
    [InlineData("-10,00 EUR", "EUR", -10)]
    public void CurrencyComesFromTheRowOrTheDefaultOfTheProfile(string total, string currency, int amount)
    {
        var text = new TextBuilder().Header().Add(40, 160, $"1 A-1 Oak shelf 2 pcs {total}").Add(40, 200, "Total: 10,00").Build();

        var invoice = InvoiceExtractor.Extract(text, TestLayout.Profile with { DefaultCurrency = "CHF" }, TestLayout.Settings)
            .Value.Invoices[0].Invoice;

        invoice.Items[0].Value!.Currency.ShouldBe(currency);
        invoice.Items[0].Value!.Amount.ShouldBe(amount);
        invoice.TotalValue!.Currency.ShouldBe(currency);
    }

    [Fact]
    public void AnAmountWithoutCurrencyIsUnreadableWhenTheProfileNamesNoDefault()
    {
        // A foreign currency read as euros would bypass the conversion: without a printed currency and without a default of the
        // profile the amount is not read, and the invoice cannot be exported.
        var text = new TextBuilder().Header().Add(40, 160, "1 A-1 Oak shelf 2 pcs 10,00").Add(40, 200, "Total: 10,00").Build();

        var extracted = InvoiceExtractor.Extract(text, TestLayout.Profile with { DefaultCurrency = null }, TestLayout.Settings)
            .Value.Invoices[0];

        extracted.Invoice.Items[0].Value.ShouldBeNull();
        extracted.Invoice.TotalValue.ShouldBeNull();
    }

    [Fact]
    public void AmountsWithDecimalPointAreReadWhenTheProfileSaysSo()
    {
        var profile = TestLayout.Profile with { AmountSeparator = DecimalSeparator.Point };
        var text = new TextBuilder().Header().Add(40, 160, "1 A-1 Oak shelf 1,000 pcs 1,234.50 EUR").Build();

        var item = InvoiceExtractor.Extract(text, profile, TestLayout.Settings).Value.Invoices[0].Invoice.Items[0];

        item.Quantity!.Amount.ShouldBe(1000m);
        item.Value!.Amount.ShouldBe(1234.50m);
    }

    [Fact]
    public void BothAddressesAreSplitAtTheDeliveryColumn()
    {
        var text = new TextBuilder().Header()
            .Add(300, 92, "Sample Warehouse")
            .Add(300, 104, "Dock 4")
            .Add(300, 116, "2 Harbour Street")
            .Add(300, 128, "NO-0150 Oslo")
            .Build();

        var extracted = Extract(text).Invoices[0];

        extracted.Invoice.Importer.ShouldBe(new Address
        {
            Name = "Sample Trading Ltd",
            Street = "1 Example Road",
            PostalCode = "8000",
            City = "Zürich",
            Country = extracted.Invoice.Importer!.Country,
        });
        var delivery = extracted.Invoice.DeliveryAddress!;
        delivery.Name.ShouldBe("Sample Warehouse");
        delivery.Addition.ShouldBe("Dock 4");
        delivery.Street.ShouldBe("2 Harbour Street");
        delivery.PostalCode.ShouldBe("0150");
        delivery.City.ShouldBe("Oslo");
        delivery.Country!.Value.ShouldBe("NO");
        extracted.Sources.Count(source => source.Field == InvoiceFieldNames.DeliveryAddress).ShouldBe(4);
        extracted.Sources.Where(source => source.Field == InvoiceFieldNames.Importer).ShouldAllBe(source => source.Right < 300);
    }

    [Fact]
    public void AddressWithoutCountryLineIsReported()
    {
        var text = new TextBuilder()
            .Add(40, 50, "Invoice 1001")
            .Add(40, 80, "Importer")
            .Add(40, 92, "Sample Trading Ltd")
            .Add(40, 104, "1 Example Road")
            .Add(40, 116, "Zürich")
            .Add(40, 140, "Pos Item Description")
            .Build();

        var document = Extract(text);

        var issue = document.Issues.ShouldHaveSingleItem();
        issue.Code.ShouldBe("EXT005");
        issue.Field.ShouldBe("invoices[0].importer");
        var importer = document.Invoices[0].Invoice.Importer!;
        importer.Name.ShouldBe("Sample Trading Ltd");
        importer.Street.ShouldBe("1 Example Road");
        importer.Addition.ShouldBe("Zürich");
        importer.Country.ShouldBeNull();
    }

    [Fact]
    public void AddressStopsAfterTheConfiguredNumberOfLines()
    {
        var text = new TextBuilder().Add(40, 50, "Invoice 1001").Add(40, 80, "Importer");
        for (var line = 1; line <= 8; line++)
        {
            text.Add(40, 80 + (line * 12), $"Line {line}");
        }

        var extracted = Extract(text.Build()).Invoices[0];

        extracted.Sources.Count(source => source.Field == InvoiceFieldNames.Importer).ShouldBe(5);
    }

    [Fact]
    public void InvoiceWithoutAddressHeadingHasNoAddresses()
    {
        var invoice = Extract(new TextBuilder().Add(40, 50, "Invoice 1001").Build()).Invoices[0].Invoice;

        invoice.Importer.ShouldBeNull();
        invoice.DeliveryAddress.ShouldBeNull();
        invoice.Items.ShouldBeEmpty();
    }

    [Fact]
    public void StatementEndsAtAGapAndAtTheLineLimit()
    {
        var text = new TextBuilder().Add(40, 50, "Invoice 1001")
            .Add(300, 100, "The exporter declares")
            .Add(300, 112, "line two")
            .Add(300, 124, "line three")
            .Add(300, 136, "line four")
            .Build();
        var gap = new TextBuilder().Add(40, 50, "Invoice 1001")
            .Add(300, 100, "The exporter declares")
            .Add(40, 112, "left column only")
            .Add(300, 124, "after a gap")
            .Build();

        Extract(text).Invoices[0].PrintedPreferenceStatement.ShouldBe("The exporter declares line two line three");
        Extract(gap).Invoices[0].PrintedPreferenceStatement.ShouldBe("The exporter declares");

        // Neither ended at a closing pattern or the end of a sentence: the boundary is unclear.
        Extract(text).Invoices[0].PrintedPreferenceStatementUnclear.ShouldBeTrue();
        Extract(gap).Invoices[0].PrintedPreferenceStatementUnclear.ShouldBeTrue();
    }

    [Fact]
    public void StatementEndsAtTheEndOfItsSentenceAndNotTakesTheLineThatFollowsDirectly()
    {
        var text = new TextBuilder().Add(40, 50, "Invoice 1001")
            .Add(300, 100, "The exporter declares")
            .Add(300, 112, "preferential origin.")
            .Add(300, 124, "Bank: Sample Bank, IBAN XX00")
            .Build();

        var extracted = Extract(text).Invoices[0];

        extracted.PrintedPreferenceStatement.ShouldBe("The exporter declares preferential origin.");
        extracted.PrintedPreferenceStatementUnclear.ShouldBeFalse();
        extracted.Sources.Where(source => source.Field == InvoiceFieldNames.PreferenceStatement).Select(source => source.Top).ShouldBe([100, 112]);
    }

    [Fact]
    public void AnAbbreviationAtTheEndOfALineIsNoEndOfSentence()
    {
        var text = new TextBuilder().Add(40, 50, "Invoice 1001")
            .Add(300, 100, "The exporter, authorisation No.")
            .Add(300, 112, "DE 1234, declares origin.")
            .Build();

        var extracted = Extract(text).Invoices[0];

        extracted.PrintedPreferenceStatement.ShouldBe("The exporter, authorisation No. DE 1234, declares origin.");
        extracted.PrintedPreferenceStatementUnclear.ShouldBeFalse();
    }

    [Fact]
    public void TheEndPatternOfTheProfileOverridesTheEndOfSentence()
    {
        var text = new TextBuilder().Add(40, 50, "Invoice 1001")
            .Add(300, 100, "The exporter declares")
            .Add(300, 112, "origin EU.")
            .Add(300, 124, "Signed: Sample")
            .Build();
        var profile = TestLayout.Profile with { Statement = TestLayout.Profile.Statement with { EndPattern = "Signed: " } };

        var extracted = Extract(text, profile).Invoices[0];

        extracted.PrintedPreferenceStatement.ShouldBe("The exporter declares origin EU. Signed: Sample");
        extracted.PrintedPreferenceStatementUnclear.ShouldBeFalse();
    }

    [Fact]
    public void IgnoredLinesNeverReachTheRules()
    {
        var text = new TextBuilder().Header().Item(160, "1").Add(40, 225, "Page 1").Totals(240).Build();

        Extract(text).Issues.ShouldBeEmpty();
    }

    [Fact]
    public void SecondInvoiceOnANewPageOwnsTheLinesAboveItsTitle()
    {
        var text = new TextBuilder().Header("1001").Item(160, "1")
            .NextPage()
            .Add(40, 20, "Sample Exporter Ltd - letterhead")
            .Header("1002").Item(160, "1").Totals(240)
            .Build();

        var document = Extract(text);

        document.Issues.ShouldBeEmpty();
        document.Invoices.Select(invoice => invoice.Invoice.Number.Value).ShouldBe(["1001", "1002"]);
        document.Invoices.Select(invoice => invoice.FirstPage).ShouldBe([1, 2]);
        document.Invoices[0].Invoice.TotalValue.ShouldBeNull();
        document.Invoices[1].Invoice.TotalValue.ShouldNotBeNull();
    }

    [Fact]
    public void SecondInvoiceBelowItemsOnTheSamePageLeavesThemWithTheFirst()
    {
        var text = new TextBuilder().Header("1001")
            .NextPage()
            .Item(40, "1")
            .Add(40, 150, "Invoice 1002")
            .Add(40, 170, "Pos Item Description")
            .Item(190, "1").Item(250, "2")
            .Build();

        var document = Extract(text);

        document.Invoices.Select(invoice => invoice.Invoice.Items.Count).ShouldBe([1, 2]);
        document.Invoices[1].FirstPage.ShouldBe(2);
    }

    [Fact]
    public void FingerprintNeedsEveryTextOfTheProfile()
    {
        var text = new TextBuilder().Header().Build();

        LayoutFingerprint.Matches(text, TestLayout.Profile).ShouldBeTrue();
        LayoutFingerprint.Matches(text, TestLayout.Profile with { Fingerprint = ["Invoice", "Credit note"] }).ShouldBeFalse();
        LayoutFingerprint.Matches(text, TestLayout.Profile with { Fingerprint = [] }).ShouldBeFalse();
    }

    [Fact]
    public void TestProfileIsValid()
    {
        LayoutProfileValidator.Validate(TestLayout.Profile).ShouldBeEmpty();
    }

    // Positions of components read like 2-1; the profile under test reads them and the headings of sets.
    private static LayoutProfile WithSetHeading() => TestLayout.Profile with
    {
        ItemTable = TestLayout.Profile.ItemTable with
        {
            RowPattern = TestLayout.Profile.ItemTable.RowPattern.Replace(@"(?<position>\d+)", @"(?<position>\d+(?:-\d+)?)", StringComparison.Ordinal),
            SetHeaderPattern = @"^(?<position>\d+)\s+S-\d+\b",
        },
    };

    private static ExtractedDocument Extract(DocumentText text, LayoutProfile? profile = null)
    {
        var result = InvoiceExtractor.Extract(text, profile ?? TestLayout.Profile, TestLayout.Settings);
        result.IsSuccess.ShouldBeTrue();
        return result.Value;
    }
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Extraction;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Pdf.Text;
using PdfTextReaderTests = ZollAusfuhr.Pdf.Tests.Text.PdfTextReaderTests;

namespace ZollAusfuhr.Pdf.Tests.Extraction;

/// <summary>Reads the synthetic sample invoices with the sample layout profile of the repository.</summary>
public sealed class SampleInvoiceExtractionTests
{
    private const string StatementEnglish =
        "The exporter of the products covered by this document declares that, except where otherwise "
        + "clearly indicated, these products are of EU preferential origin.";

    public static TheoryData<string> Samples => PdfTextReaderTests.Samples;

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EverySampleIsReadCompletelyAndWithoutFindings(string file)
    {
        var document = await SampleDocuments.Extract(file);

        document.Issues.ShouldBeEmpty();
        document.Invoices.ShouldNotBeEmpty();
        var items = document.Invoices.SelectMany(invoice => invoice.Invoice.Items).ToList();
        items.ShouldAllBe(item => item.Quantity != null && item.Value != null && item.HsCode != null && item.Origin != null);
        items.ShouldAllBe(item => item.NetMass != null && item.GrossMass != null && item.PreferenceMark != PreferenceMark.Unspecified);
        document.Invoices.ShouldAllBe(invoice => invoice.Invoice.Date != null && invoice.Invoice.Importer != null);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task ItemsAndFreightAddUpToThePrintedTotalOfTheDocument(string file)
    {
        var invoices = (await SampleDocuments.Extract(file)).Invoices.Select(invoice => invoice.Invoice).ToList();

        var items = invoices.SelectMany(invoice => invoice.Items).Sum(item => item.Value!.Amount);
        var freight = invoices.Sum(invoice => invoice.Freight?.Amount ?? 0m);
        var printed = invoices.Sum(invoice => invoice.TotalValue?.Amount ?? 0m);

        (items + freight).ShouldBe(printed);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task EverySourcePointsToTextOnItsPage(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", file);
        var text = (await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(path, TestContext.Current.CancellationToken)).Value;
        var document = await SampleDocuments.Extract(file);

        foreach (var source in document.Invoices.SelectMany(invoice => invoice.Sources))
        {
            var words = text.Pages[source.Page - 1].Lines
                .Where(line => Math.Abs(line.Top - source.Top) < 0.01)
                .SelectMany(line => line.Words)
                .Where(word => word.Left >= source.Left - 0.01 && word.Right <= source.Right + 0.01);
            string.Join(' ', words.Select(word => word.Text)).ShouldContain(source.Text, Case.Sensitive, source.Field);
        }
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task TheSampleProfileRecognisesEverySample(string file)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "samples", "invoices", file);
        var text = (await new PdfTextReader(new PdfReaderOptions(), TimeProvider.System).ReadAsync(path, TestContext.Current.CancellationToken)).Value;

        LayoutFingerprint.Matches(text, await SampleDocuments.Profile()).ShouldBeTrue();
    }

    [Fact]
    public async Task StandardInvoiceHeaderTotalsAndStatement()
    {
        var extracted = (await SampleDocuments.Extract("standard-single-invoice.pdf")).Invoices.ShouldHaveSingleItem();
        var invoice = extracted.Invoice;

        invoice.Number.Value.ShouldBe("900101-11012027");
        invoice.DeliveryNoteNumber.ShouldBe("LIA900101");
        invoice.Date.ShouldBe(new DateOnly(2027, 1, 11));
        invoice.Incoterm!.Value.ShouldBe("DAP");
        invoice.TotalValue!.Amount.ShouldBe(918.80m);
        invoice.TotalValue.Currency.ShouldBe("EUR");
        invoice.TotalGrossMass!.Kilograms.ShouldBe(83.40m);
        invoice.TotalNetMass!.Kilograms.ShouldBe(71.90m);
        invoice.GrossMassIncludingLoadCarriers!.Kilograms.ShouldBe(103.40m);
        invoice.Packages.ShouldBe(3);
        invoice.Freight.ShouldBeNull();
        invoice.DeliveryAddress.ShouldBeNull();
        extracted.FirstPage.ShouldBe(1);
        extracted.PrintedPreferenceStatement.ShouldBe(StatementEnglish);
    }

    [Fact]
    public async Task StandardInvoiceImporterAndItems()
    {
        var invoice = (await SampleDocuments.Extract("standard-single-invoice.pdf")).Invoices[0].Invoice;

        invoice.Importer.ShouldBe(new Address
        {
            Name = "Nordlys Interiør AS",
            Street = "Eksempelveien 1",
            PostalCode = "0001",
            City = "Oslo",
            Country = invoice.Importer!.Country,
        });
        invoice.Importer.Country!.Value.ShouldBe("NO");
        invoice.Items.Count.ShouldBe(3);
        var shelf = invoice.Items[1];
        shelf.Position.ShouldBe("2");
        shelf.ItemNumber.ShouldBe("100102");
        shelf.Description.ShouldBe("Wandregal MUSTER, 40 x 9 x 16 cm Eiche massiv, geölt");
        shelf.Quantity!.Amount.ShouldBe(5m);
        shelf.Quantity.Unit.ShouldBe("Stk");
        shelf.Value!.Amount.ShouldBe(140.00m);
        shelf.NetMass!.Kilograms.ShouldBe(6.50m);
        shelf.GrossMass!.Kilograms.ShouldBe(9.00m);
        shelf.HsCode!.Value.ShouldBe("94036090");
        shelf.Origin!.Value.ShouldBe("DE");
        shelf.FederalStateOfOrigin!.Value.ShouldBe("08");
        shelf.PreferenceMark.ShouldBe(PreferenceMark.Preferential);
        invoice.Items[2].Origin!.Value.ShouldBe("SI");
        invoice.Items[2].FederalStateOfOrigin.ShouldBeNull();
    }

    [Fact]
    public async Task SourcesNameThePlaceOfEveryValue()
    {
        var sources = (await SampleDocuments.Extract("standard-single-invoice.pdf")).Invoices[0].Sources;

        var number = sources.Single(source => source.Field == InvoiceFieldNames.Number);
        number.Text.ShouldBe("900101-11012027");
        number.Page.ShouldBe(1);
        number.Top.ShouldBe(70, 0.01);
        number.Left.ShouldBeGreaterThan(40);

        var hsCode = sources.Single(source => source.Field == "items[0].hsCode");
        hsCode.Text.ShouldBe("94036090");
        hsCode.Right.ShouldBe(560, 0.5);
        hsCode.Top.ShouldBe(250, 0.01);

        sources.Count(source => source.Field == InvoiceFieldNames.Importer).ShouldBe(3);
        sources.Count(source => source.Field == "items[0].description").ShouldBe(2);
        sources.Where(source => source.Field == InvoiceFieldNames.PreferenceStatement).ShouldAllBe(source => source.Left >= 299);
        sources.Single(source => source.Field == "items[1].origin").Text.ShouldBe("Deutschland (Baden-Württemberg)");
    }

    [Fact]
    public async Task ConsolidatedDocumentHasTwoInvoicesAndTheLastCarriesTheTotals()
    {
        var document = await SampleDocuments.Extract("consolidated-two-invoices.pdf");

        document.Invoices.Select(invoice => invoice.Invoice.Number.Value).ShouldBe(["900201-12012027", "900202-12012027"]);
        document.Invoices.Select(invoice => invoice.FirstPage).ShouldBe([1, 2]);
        document.Invoices.Select(invoice => invoice.Invoice.Items.Count).ShouldBe([4, 1]);
        document.Invoices.Select(invoice => invoice.Invoice.DeliveryNoteNumber).ShouldBe(["LIA900201", "LIA900202"]);

        var first = document.Invoices[0];
        first.Invoice.TotalValue.ShouldBeNull();
        first.Invoice.Incoterm.ShouldBeNull();
        first.PrintedPreferenceStatement.ShouldBeNull();
        first.Sources.ShouldAllBe(source => source.Page == 1);

        var last = document.Invoices[1];
        last.Invoice.TotalValue!.Amount.ShouldBe(2398.00m);
        last.Invoice.TotalGrossMass!.Kilograms.ShouldBe(0m);
        last.Invoice.TotalNetMass!.Kilograms.ShouldBe(0m);
        last.Invoice.GrossMassIncludingLoadCarriers.ShouldBeNull();
        last.Invoice.Packages.ShouldBeNull();
        last.Invoice.Items[0].PreferenceMark.ShouldBe(PreferenceMark.NonPreferential);
        last.PrintedPreferenceStatement.ShouldBe(StatementEnglish);
        last.Sources.ShouldAllBe(source => source.Page == 2);
    }

    [Fact]
    public async Task FreightRowIsNotAnItemButCountsAsFreight()
    {
        var extracted = (await SampleDocuments.Extract("freight-item.pdf")).Invoices.ShouldHaveSingleItem();
        var invoice = extracted.Invoice;

        invoice.Items.Select(item => item.ItemNumber).ShouldBe(["200201", "200305"]);
        invoice.Freight!.Amount.ShouldBe(85.00m);
        invoice.Freight.Currency.ShouldBe("EUR");
        invoice.TotalValue!.Amount.ShouldBe(1326.60m);
        invoice.Packages.ShouldBe(2);
        extracted.Sources.Single(source => source.Field == InvoiceFieldNames.Freight).Text.ShouldBe("85,00");
        extracted.PrintedPreferenceStatement!.ShouldStartWith("Der Ausführer der Waren");
        extracted.PrintedPreferenceStatement.ShouldEndWith("präferenzbegünstigte EU Ursprungswaren sind.");
    }

    [Fact]
    public async Task DeliveryAddressIsReadFromTheRightColumn()
    {
        var invoice = (await SampleDocuments.Extract("freight-item.pdf")).Invoices[0].Invoice;

        invoice.Importer!.Name.ShouldBe("Beispiel Wohnen AG");
        invoice.Importer.Street.ShouldBe("Musterweg 5");
        invoice.Importer.City.ShouldBe("Zürich");
        invoice.DeliveryAddress!.Name.ShouldBe("Beispiel Wohnen AG, Lager");
        invoice.DeliveryAddress.Street.ShouldBe("Probestrasse 12");
        invoice.DeliveryAddress.PostalCode.ShouldBe("4000");
        invoice.DeliveryAddress.City.ShouldBe("Basel");
        invoice.DeliveryAddress.Country!.Value.ShouldBe("CH");
    }

    [Fact]
    public async Task LongItemNumberDoesNotLeakIntoTheDescription()
    {
        var item = (await SampleDocuments.Extract("long-item-number.pdf")).Invoices[0].Invoice.Items[0];

        item.ItemNumber.ShouldBe("100101-000123-XL");
        item.Description.ShouldBe("Wandregal MUSTER, 60 x 9 x 16 cm Eiche massiv, geölt");
    }

    [Fact]
    public async Task PreferenceMarkIsNeverReadAsOrigin()
    {
        var items = (await SampleDocuments.Extract("non-eu-origin.pdf")).Invoices[0].Invoice.Items;

        items.Select(item => item.Origin!.Value).ShouldBe(["DE", "CN", "ID"]);
        items.Select(item => item.PreferenceMark).ShouldBe(
            [PreferenceMark.Preferential, PreferenceMark.NonPreferential, PreferenceMark.Preferential]);
    }

    [Fact]
    public async Task ItemsOnFollowingPagesBelongToTheSameInvoice()
    {
        var extracted = (await SampleDocuments.Extract("many-items.pdf")).Invoices.ShouldHaveSingleItem();

        extracted.Invoice.Items.Count.ShouldBe(14);
        extracted.Invoice.Items.Select(item => item.Position).ShouldBe(Enumerable.Range(1, 14).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        extracted.Sources.Select(source => source.Page).Max().ShouldBeGreaterThan(1);
        extracted.Invoice.Packages.ShouldBe(9);
        extracted.Invoice.GrossMassIncludingLoadCarriers!.Kilograms.ShouldBe(1250.00m);
    }

    [Fact]
    public async Task DestinationOutsideTheTenantListIsStillRead()
    {
        var invoice = (await SampleDocuments.Extract("unknown-destination.pdf")).Invoices[0].Invoice;

        invoice.Importer!.Country!.Value.ShouldBe("JP");
        invoice.Importer.PostalCode.ShouldBe("100-0001");
        invoice.Incoterm!.Value.ShouldBe("FCA");
    }
}

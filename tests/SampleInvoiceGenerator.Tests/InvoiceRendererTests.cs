using Shouldly;
using UglyToad.PdfPig;
using Xunit;

namespace ZollAusfuhr.Tools.SampleInvoiceGenerator.Tests;

public sealed class InvoiceRendererTests
{
    public static TheoryData<string> DocumentNames => [.. SampleCatalog.Documents.Select(document => document.Name)];

    [Fact]
    public void DocumentNamesAreUnique()
    {
        SampleCatalog.Documents.Select(document => document.Name).ShouldBeUnique();
    }

    [Theory]
    [MemberData(nameof(DocumentNames))]
    public void RenderingTwiceGivesIdenticalFiles(string name)
    {
        var document = Find(name);

        InvoiceRenderer.Render(document).ShouldBe(InvoiceRenderer.Render(document));
    }

    [Theory]
    [MemberData(nameof(DocumentNames))]
    public void EveryInvoiceStartsOnItsOwnPageWithNumberAndDeliveryNote(string name)
    {
        var document = Find(name);
        var pages = ReadPages(InvoiceRenderer.Render(document));

        foreach (var invoice in document.Invoices)
        {
            pages.ShouldContain(page =>
                page.Contains($"Handelsrechnung {invoice.Number}", StringComparison.Ordinal)
                && page.Contains($"Lieferschein Nr.: {invoice.DeliveryNote}", StringComparison.Ordinal));
        }

        pages.Count(page => page.Contains("Handelsrechnung ", StringComparison.Ordinal)).ShouldBe(document.Invoices.Count);
    }

    [Theory]
    [MemberData(nameof(DocumentNames))]
    public void CommittedSampleMatchesTheGenerator(string name)
    {
        var committed = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "samples", "invoices", name + ".pdf"));

        ReadPages(committed).ShouldBe(ReadPages(InvoiceRenderer.Render(Find(name))));
    }

    [Fact]
    public void StandardInvoicePrintsTotalsPackagesAndStatement()
    {
        var text = ReadAll("standard-single-invoice");

        text.ShouldContain("Sendungs-Warenwert: 918,80 EUR");
        text.ShouldContain("Sendungsgewicht brutto: 83,40 kg");
        text.ShouldContain("Sendungsgewicht netto: 71,90 kg");
        text.ShouldContain("Bruttogewicht inkl. Ladungsträger: 103,40 kg");
        text.ShouldContain("Colli: 3 Col.");
        text.ShouldContain("The exporter of the products");
        text.ShouldContain("Frankatur: DAP Incoterms 2020");
    }

    [Fact]
    public void ConsolidatedShipmentPrintsZeroWeightTotalsAndBlankLoadCarrierLine()
    {
        var text = ReadAll("consolidated-two-invoices");

        text.ShouldContain("Sendungs-Warenwert: 2.398,00 EUR");
        text.ShouldContain("Sendungsgewicht brutto: 0,00 kg");
        text.ShouldContain("Sendungsgewicht netto: 0,00 kg");
        text.ShouldContain("Bruttogewicht inkl. Ladungsträger:__________");
        text.ShouldNotContain("Colli:");
    }

    [Fact]
    public void FreightRowCountsTowardsTheInvoiceValue()
    {
        var text = ReadAll("freight-item");

        text.ShouldContain("FRACHT");
        text.ShouldContain("Frachtkosten");
        text.ShouldContain("Sendungs-Warenwert: 1.326,60 EUR");
        text.ShouldContain("Colli: umverpackt in 2 Col.");
    }

    [Fact]
    public void LongItemNumberOverlapsTheDescriptionColumn()
    {
        using var pdf = PdfDocument.Open(InvoiceRenderer.Render(Find("long-item-number")));
        var letters = pdf.GetPage(1).Letters;
        var numberEnd = letters.Where(letter => Math.Abs(letter.StartBaseLine.X - InvoiceLayout.ItemNumberX) < 80
            && Math.Abs(letter.StartBaseLine.Y - (InvoiceLayout.PageHeight - InvoiceLayout.FirstRowTop)) < 0.5
            && letter.StartBaseLine.X < InvoiceLayout.DescriptionX + 20)
            .Max(letter => letter.EndBaseLine.X);

        numberEnd.ShouldBeGreaterThan(InvoiceLayout.DescriptionX);
    }

    [Fact]
    public void ManyItemsContinueOnFurtherPages()
    {
        var pages = ReadPages(InvoiceRenderer.Render(Find("many-items")));

        pages.Count.ShouldBeGreaterThan(1);
        pages[^1].ShouldContain($"Page {pages.Count} of {pages.Count}");
        pages[^1].ShouldContain("Sendungs-Warenwert:");
    }

    [Fact]
    public void FontIsEmbeddedAsSubset()
    {
        // A subset holds only the glyphs used in the document; this is what makes later corrections need a fallback font.
        InvoiceRenderer.Render(Find("eu-destination")).Length.ShouldBeLessThan(40_000);
    }

    private static SampleDocument Find(string name) => SampleCatalog.Documents.Single(document => document.Name == name);

    private static string ReadAll(string name) => string.Join('\n', ReadPages(InvoiceRenderer.Render(Find(name))));

    private static List<string> ReadPages(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return [.. document.GetPages().Select(page => page.Text)];
    }
}

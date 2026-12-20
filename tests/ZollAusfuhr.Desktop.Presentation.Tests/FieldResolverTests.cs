using Shouldly;
using Xunit;
using ZollAusfuhr.Desktop.Presentation.Details;

namespace ZollAusfuhr.Desktop.Presentation.Tests;

public sealed class FieldResolverTests
{
    private static (int? Invoice, FindingTarget Target, string Path) Resolve(string field) => FieldResolver.Resolve(field, _ => 3);

    [Theory]
    [InlineData("invoices[0].number", 0, "invoices[0].number")]
    [InlineData("invoices[1].packages", 1, "invoices[1].packages")]
    [InlineData("invoices[0].importer", 0, "invoices[0].importer")]
    [InlineData("invoices[0].importer.country", 0, "invoices[0].importer")]
    [InlineData("invoices[2].deliveryAddress.postalCode", 2, "invoices[2].deliveryAddress")]
    [InlineData("invoices[0].incotermPlace", 0, "invoices[0].incoterm")]
    [InlineData("invoices[0].items[2].hsCode", 0, "invoices[0].items[2].hsCode")]
    [InlineData("invoices[0].items[0].unknownPart", 0, "invoices[0].items[0].description")]
    public void AFindingSitsAtTheValueThePanelShows(string field, int invoice, string path)
    {
        var (resolvedInvoice, target, resolved) = Resolve(field);

        resolvedInvoice.ShouldBe(invoice);
        target.ShouldBe(FindingTarget.Field);
        resolved.ShouldBe(path);
    }

    [Theory]
    [InlineData("invoices[0].items")]
    [InlineData("invoices[0].items[5].hsCode")]
    public void AFindingAboutTheTableHasNoValue(string field) =>
        Resolve(field).Target.ShouldBe(FindingTarget.ItemTable);

    [Theory]
    [InlineData("skippedInvoices[0].number")]
    [InlineData("somethingElse")]
    public void AFindingOutsideOfAnInvoiceBelongsToTheDocument(string field)
    {
        var (invoice, target, path) = Resolve(field);

        invoice.ShouldBeNull();
        target.ShouldBe(FindingTarget.Document);
        path.ShouldBeEmpty();
    }

    [Fact]
    public void AnUnknownValueOfAnInvoiceBelongsToTheDocumentButKeepsItsInvoice()
    {
        var (invoice, target, _) = Resolve("invoices[1].somethingNew");

        invoice.ShouldBe(1);
        target.ShouldBe(FindingTarget.Document);
    }
}

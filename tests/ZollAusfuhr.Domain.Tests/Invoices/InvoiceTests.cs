using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tests.Invoices;

public sealed class InvoiceTests
{
    [Fact]
    public void InvoiceStartsWithoutItemsAndUnknownValues()
    {
        var invoice = new Invoice(InvoiceNumber.TryCreate("RE-1").Value);

        invoice.Number.Value.ShouldBe("RE-1");
        invoice.Items.ShouldBeEmpty();
        invoice.TotalValue.ShouldBeNull();
        invoice.Packages.ShouldBeNull();
    }

    [Fact]
    public void LineItemCarriesCustomsData()
    {
        var item = new LineItem
        {
            ItemNumber = "4711",
            HsCode = HsCode.TryCreate("94036010").Value,
            Origin = CountryCode.TryCreate("DE").Value,
            FederalStateOfOrigin = FederalStateCode.TryCreate("08").Value,
            PreferenceMark = PreferenceMark.NonPreferential,
            Value = Money.Euro(10m),
        };

        var invoice = new Invoice(InvoiceNumber.TryCreate("RE-1").Value)
        {
            Items = [item],
            DeliveryAddress = new Address { Name = "Muster AG", Country = CountryCode.TryCreate("CH").Value },
        };

        invoice.Items.ShouldHaveSingleItem().PreferenceMark.ShouldBe(PreferenceMark.NonPreferential);
        invoice.DeliveryAddress!.Country!.Value.ShouldBe("CH");
    }

    [Fact]
    public void InvoiceRequiresNumber()
    {
        Should.Throw<ArgumentNullException>(() => new Invoice(null!));
    }
}

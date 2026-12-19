using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Currency;

namespace ZollAusfuhr.Domain.Tests.Common;

public sealed class EuroConverterTests
{
    private static readonly DateOnly From = new(2026, 11, 1);
    private static readonly DateOnly To = new(2026, 11, 30);

    [Fact]
    public void ACurrencyListedTwiceWithTheSameRateIsUsedOnce()
    {
        var converter = new EuroConverter([new("USD", 1.25m, From, To), new("USD", 1.25m, From, To)], From);

        converter.TryToEuro("USD", 125m).ShouldBe(100m);
        converter.Rates.Count().ShouldBe(1);
    }

    [Fact]
    public void ACurrencyListedTwiceWithDifferentRatesHasNoRateAndDoesNotThrow()
    {
        var converter = new EuroConverter([new("USD", 1.25m, From, To), new("USD", 1.30m, From, To), new("CHF", 0.9m, From, To)], From);

        converter.TryToEuro("USD", 125m).ShouldBeNull();
        converter.TryToEuro("CHF", 90m).ShouldBe(100m);
    }
}

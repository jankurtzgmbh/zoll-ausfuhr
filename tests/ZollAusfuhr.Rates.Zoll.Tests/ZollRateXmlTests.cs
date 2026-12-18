using System.Net;
using System.Text;
using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Ports;

namespace ZollAusfuhr.Rates.Zoll.Tests;

public sealed class ZollRateXmlTests
{
    // Invented rates in the form of the published export.
    private const string Sample = """
        <?xml version="1.0" encoding="UTF-8" ?>
        <kurse>
        <kurs id="1"><land>Vereinigte Staaten</land><iso2>US</iso2><kurswert>1,2000</kurswert><iso3>USD</iso3><startdatum>01.11.2026</startdatum><enddatum>30.11.2026</enddatum></kurs>
        <kurs id="2"><land>Russland</land><iso2>RU</iso2><kurswert></kurswert><iso3>RUB</iso3><startdatum>01.11.2026</startdatum><enddatum>30.11.2026</enddatum></kurs>
        <kurs id="3"><land>Vereinigte Staaten</land><iso2>US</iso2><kurswert>1,2500</kurswert><iso3>USD</iso3><startdatum>01.12.2026</startdatum><enddatum>31.12.2026</enddatum></kurs>
        </kurse>
        """;

    [Fact]
    public void ReadsGermanDecimalsAndSkipsCurrenciesWithoutRate()
    {
        var result = ZollRateXml.Parse(new MemoryStream(Encoding.UTF8.GetBytes(Sample)), "key");

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count.ShouldBe(2);
        result.Value[0].Currency.ShouldBe("USD");
        result.Value[0].UnitsPerEuro.ShouldBe(1.2m);
        result.Value[0].ValidFrom.ShouldBe(new DateOnly(2026, 11, 1));
        result.Value[0].ValidTo.ShouldBe(new DateOnly(2026, 11, 30));
    }

    [Theory]
    [InlineData("<kurse><kurs><iso3>USD</iso3><kurswert>1.2000</kurswert><startdatum>01.11.2026</startdatum><enddatum>30.11.2026</enddatum></kurs></kurse>")]
    [InlineData("<kurse><kurs><iso3>USD</iso3><kurswert>0,0000</kurswert><startdatum>01.11.2026</startdatum><enddatum>30.11.2026</enddatum></kurs></kurse>")]
    [InlineData("<kurse><kurs><iso3>USD</iso3><kurswert>1,2</kurswert><startdatum>30.11.2026</startdatum><enddatum>01.11.2026</enddatum></kurs></kurse>")]
    [InlineData("<anderes/>")]
    [InlineData("kein xml")]
    [InlineData("<!DOCTYPE kurse [<!ENTITY x \"y\">]><kurse/>")]
    public void RejectsAnythingThatIsNotInTheExpectedForm(string xml)
    {
        ZollRateXml.Parse(new MemoryStream(Encoding.UTF8.GetBytes(xml)), "key").IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public void RequestAsksForTheWholeMonthOfTheDay()
    {
        var uri = ZollExchangeRateProvider.RequestUri(new Uri("https://example.test/export.xml"), new DateOnly(2028, 2, 10));

        uri.Query.ShouldContain("startdatum_tag2=01&startdatum_monat2=02&startdatum_jahr2=2028");
        uri.Query.ShouldContain("enddatum_tag2=29&enddatum_monat2=02&enddatum_jahr2=2028");
        uri.Query.ShouldContain("kursart=1");
    }

    [Fact]
    public async Task ProviderReturnsTheRatesOfTheDay()
    {
        var provider = new ZollExchangeRateProvider(new HttpClient(new Stub(HttpStatusCode.OK, Sample)), new Uri("https://example.test/export.xml"));

        var result = await provider.GetRatesAsync(new DateOnly(2026, 11, 15), CancellationToken.None);

        result.Value.Select(rate => rate.UnitsPerEuro).ShouldBe([1.2m]);
    }

    [Fact]
    public async Task ProviderFailsOnServerErrorInsteadOfGuessing()
    {
        var provider = new ZollExchangeRateProvider(new HttpClient(new Stub(HttpStatusCode.ServiceUnavailable, string.Empty)));

        var result = await provider.GetRatesAsync(new DateOnly(2026, 11, 15), CancellationToken.None);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.MessageKey.ShouldBe(ExportMessageKeys.RatesUnavailable);
    }

    private sealed class Stub(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "text/xml") });
    }
}

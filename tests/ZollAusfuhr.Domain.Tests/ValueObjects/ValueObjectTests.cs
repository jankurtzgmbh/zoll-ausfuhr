using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tests.ValueObjects;

public sealed class ValueObjectTests
{
    [Theory]
    [InlineData("94036010", "94036010")]
    [InlineData(" 9403 6010 ", "94036010")]
    public void HsCodeValidInputIsNormalised(string input, string expected)
    {
        var result = HsCode.TryCreate(input);

        result.Value.Value.ShouldBe(expected);
        result.Value.Subheading.ShouldBe("940360");
        result.Value.Subdivision.ShouldBe("10");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("9403601")]
    [InlineData("940360100")]
    [InlineData("9403601A")]
    public void HsCodeInvalidInputIsRejected(string? input)
    {
        var result = HsCode.TryCreate(input);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Kind.ShouldBe(ErrorKind.Invalid);
        result.Error.MessageKey.ShouldBe(HsCode.InvalidMessageKey);
    }

    [Theory]
    [InlineData("ch", true)]
    [InlineData("NO", true)]
    [InlineData("C", false)]
    [InlineData("CHE", false)]
    [InlineData("C1", false)]
    public void CountryCodeAcceptsTwoLetters(string input, bool valid)
    {
        CountryCode.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Fact]
    public void CountryCodeIsUpperCase()
    {
        CountryCode.TryCreate("ch").Value.Value.ShouldBe("CH");
    }

    [Theory]
    [InlineData("DE004055", true)]
    [InlineData("se060340", true)]
    [InlineData("DE00405", false)]
    [InlineData("D1004055", false)]
    [InlineData("DE00405X", false)]
    public void CustomsOfficeNumberRequiresCountryAndSixDigits(string input, bool valid)
    {
        CustomsOfficeNumber.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Theory]
    [InlineData("DE0000000", true)]
    [InlineData("DE1", true)]
    [InlineData("DE123456789012345", true)]
    [InlineData("DE1234567890123456", false)]
    [InlineData("DE", false)]
    [InlineData("0E1234", false)]
    [InlineData("DE12-34", false)]
    public void EoriRequiresCountryAndUpToFifteenCharacters(string input, bool valid)
    {
        Eori.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Theory]
    [InlineData("01", true)]
    [InlineData("08", true)]
    [InlineData("16", true)]
    [InlineData("00", false)]
    [InlineData("17", false)]
    [InlineData("8", false)]
    public void FederalStateCodeIsBetween01And16(string input, bool valid)
    {
        FederalStateCode.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Theory]
    [InlineData("dap", true)]
    [InlineData("EXW", true)]
    [InlineData("DA", false)]
    [InlineData("D4P", false)]
    public void IncotermIsThreeLetters(string input, bool valid)
    {
        Incoterm.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Theory]
    [InlineData("RE-2027-0001", true)]
    [InlineData("  ", false)]
    [InlineData("RE\u00010001", false)]
    public void InvoiceNumberIsNotEmptyAndHasNoControlCharacters(string input, bool valid)
    {
        InvoiceNumber.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Theory]
    [InlineData("MUSTER", true)]
    [InlineData("a", true)]
    [InlineData("Tenant_2-b", true)]
    [InlineData("12345678901234567890123456789012", true)]
    [InlineData("123456789012345678901234567890123", false)]
    [InlineData("", false)]
    [InlineData("-abc", false)]
    [InlineData("_abc", false)]
    [InlineData("ab c", false)]
    [InlineData("..", false)]
    [InlineData("a/b", false)]
    [InlineData("a\\b", false)]
    [InlineData("Müller", false)]
    [InlineData(" MUSTER", false)]
    public void TenantIdIsPathSafe(string input, bool valid)
    {
        TenantId.TryCreate(input).IsSuccess.ShouldBe(valid);
    }

    [Theory]
    [InlineData("CON")]
    [InlineData("con")]
    [InlineData("Nul")]
    [InlineData("AUX")]
    [InlineData("PRN")]
    [InlineData("COM1")]
    [InlineData("COM0")]
    [InlineData("LPT0")]
    [InlineData("lpt9")]
    public void TenantIdRejectsWindowsDeviceNames(string input)
    {
        TenantId.TryCreate(input).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public void TenantIdComparesCaseInsensitively()
    {
        TenantId.TryCreate("Muster").Value.ShouldBe(TenantId.TryCreate("MUSTER").Value);
        TenantId.TryCreate("Muster").Value.GetHashCode()
            .ShouldBe(TenantId.TryCreate("MUSTER").Value.GetHashCode());
    }

    [Theory]
    [InlineData("10.49", 10)]
    [InlineData("10.50", 11)]
    [InlineData("11.50", 12)]
    [InlineData("-10.50", -11)]
    public void MoneyRoundsHalfAwayFromZero(string amount, int expected)
    {
        Money.Euro(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture))
            .RoundToWholeUnits().ShouldBe(expected);
    }

    [Fact]
    public void MoneyAddsSameCurrency()
    {
        Money.Euro(1.25m).Add(Money.Euro(2.5m)).ShouldBe(Money.Euro(3.75m));
    }

    [Fact]
    public void MoneyRejectsAddingDifferentCurrencies()
    {
        var francs = Money.TryCreate(1m, "chf").Value;

        francs.Currency.ShouldBe("CHF");
        Should.Throw<InvalidOperationException>(() => Money.Euro(1m).Add(francs));
    }

    [Theory]
    [InlineData("EU")]
    [InlineData("EURO")]
    [InlineData(null)]
    public void MoneyRejectsMalformedCurrency(string? currency)
    {
        Money.TryCreate(1m, currency).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public void MassRejectsNegativeValues()
    {
        Mass.TryCreate(-0.001m).IsSuccess.ShouldBeFalse();
        Mass.TryCreate(0m).Value.ShouldBe(Mass.Zero);
        Mass.TryCreate(1.5m).Value.Add(Mass.TryCreate(2m).Value).Kilograms.ShouldBe(3.5m);
    }

    [Fact]
    public void QuantityRejectsNegativeValuesAndTrimsUnit()
    {
        Quantity.TryCreate(-1m, "Stk").IsSuccess.ShouldBeFalse();
        var quantity = Quantity.TryCreate(2m, " Stk ").Value;
        quantity.Amount.ShouldBe(2m);
        quantity.Unit.ShouldBe("Stk");
        Quantity.TryCreate(1m, null).Value.Unit.ShouldBe(string.Empty);
    }

    [Fact]
    public void ToStringReturnsValue()
    {
        HsCode.TryCreate("94036010").Value.ToString().ShouldBe("94036010");
        TenantId.TryCreate("MUSTER").Value.ToString().ShouldBe("MUSTER");
        CountryCode.TryCreate("CH").Value.ToString().ShouldBe("CH");
    }
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Configuration;
using ZollAusfuhr.Domain.Invoices;
using ZollAusfuhr.Domain.ValueObjects;

namespace ZollAusfuhr.Domain.Tests.Invoices;

public sealed class OriginGoodsTests
{
    private static readonly GlobalSettings Global = new() { EuMemberStates = ["DE", "SI"] };

    [Theory]
    [InlineData("DE", PreferenceMark.Preferential, true)]
    [InlineData("SI", PreferenceMark.Unspecified, false)]
    [InlineData(null, PreferenceMark.Preferential, true)]
    [InlineData(null, PreferenceMark.Unspecified, false)]
    [InlineData("DE", PreferenceMark.NonPreferential, false)]
    [InlineData("CN", PreferenceMark.NonPreferential, false)]
    [InlineData("CN", PreferenceMark.Unspecified, false)]
    [InlineData("CN", PreferenceMark.Preferential, false)]
    public void OnlyGoodsMarkedPreferentialAndNotOfNonEuOriginAreOriginating(string? origin, PreferenceMark mark, bool expected)
    {
        var item = new LineItem
        {
            Origin = origin is null ? null : CountryCode.TryCreate(origin).Value,
            PreferenceMark = mark,
        };

        OriginGoods.IsOriginating(item, Global).ShouldBe(expected);
    }
}

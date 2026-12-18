using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Layouts;

namespace ZollAusfuhr.Domain.Tests.Layouts;

public sealed class LayoutProfileIdTests
{
    [Theory]
    [InlineData("standard-invoice-v1")]
    [InlineData("A")]
    [InlineData("layout_2")]
    public void AcceptsPathSafeNames(string input)
    {
        LayoutProfileId.TryCreate(input).Value.Value.ShouldBe(input);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("-start")]
    [InlineData("with space")]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("name.layout")]
    [InlineData("ümlaut")]
    public void RejectsNamesThatAreNotPathSafe(string? input)
    {
        var result = LayoutProfileId.TryCreate(input);

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Kind.ShouldBe(ErrorKind.Invalid);
        result.Error.MessageKey.ShouldBe(LayoutProfileId.InvalidMessageKey);
    }

    [Fact]
    public void RejectsNamesLongerThan64Characters()
    {
        LayoutProfileId.TryCreate(new string('a', 64)).IsSuccess.ShouldBeTrue();
        LayoutProfileId.TryCreate(new string('a', 65)).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public void ComparesWithoutCase()
    {
        var lower = LayoutProfileId.TryCreate("standard").Value;
        var upper = LayoutProfileId.TryCreate("STANDARD").Value;

        lower.ShouldBe(upper);
        lower.GetHashCode().ShouldBe(upper.GetHashCode());
        upper.ToString().ShouldBe("STANDARD");
    }
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Application.Presentation;
using ZollAusfuhr.Application.Tests.Fakes;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Application.Tests.Presentation;

public sealed class PresentationDateServiceTests
{
    [Theory]
    [InlineData("2027-01-04T10:30:00Z", "2027-01-05")]
    [InlineData("2027-01-04T10:31:00Z", "2027-01-07")]
    [InlineData("2027-07-05T09:30:00Z", "2027-07-06")]
    [InlineData("2027-07-05T09:31:00Z", "2027-07-07")]
    public void ProposalUsesGermanLocalTimeIncludingDaylightSaving(string utc, string expected)
    {
        var service = new PresentationDateService(new FixedTimeProvider(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)));

        var proposal = service.Propose(Samples.Tenant("A"), Samples.Location());

        proposal.Value.ShouldBe(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void InvalidHolidayRegionIsAnError()
    {
        var service = new PresentationDateService(new FixedTimeProvider(DateTimeOffset.UnixEpoch));

        service.Propose(Samples.Tenant("A"), Samples.Location("XX")).Error!.Kind.ShouldBe(ErrorKind.Invalid);
        service.Validate(new DateOnly(2027, 1, 5), Samples.Tenant("A"), Samples.Location("XX")).IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public void ValidationUsesTodayAtTheGoodsLocation()
    {
        // 23:30 UTC on 4 January is already 5 January in Germany.
        var service = new PresentationDateService(new FixedTimeProvider(new DateTimeOffset(2027, 1, 4, 23, 30, 0, TimeSpan.Zero)));

        var issues = service.Validate(new DateOnly(2027, 1, 4), Samples.Tenant("A"), Samples.Location()).Value;

        issues.ShouldHaveSingleItem().Code.ShouldBe("PRES001");
    }
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Tests.Common;

public sealed class BerlinTimeProviderTests
{
    [Fact]
    public void LocalTimeIsTheTimeOfGermanyWhateverTheComputerIsSetTo()
    {
        var clock = BerlinTimeProvider.Instance;

        clock.LocalTimeZone.GetUtcOffset(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero)).ShouldBe(TimeSpan.FromHours(1));
        clock.LocalTimeZone.GetUtcOffset(new DateTimeOffset(2026, 7, 15, 12, 0, 0, TimeSpan.Zero)).ShouldBe(TimeSpan.FromHours(2));
        clock.GetLocalNow().Offset.ShouldBe(clock.LocalTimeZone.GetUtcOffset(clock.GetUtcNow()));
    }
}

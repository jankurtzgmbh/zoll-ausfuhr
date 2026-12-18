using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Calendar;
using ZollAusfuhr.Domain.Common;
using ZollAusfuhr.Domain.Tenants;

namespace ZollAusfuhr.Domain.Tests.Calendar;

public sealed class PresentationDateValidatorTests
{
    private static readonly DateOnly Today = new(2027, 1, 4);

    [Fact]
    public void WorkingDayInRangeHasNoIssues()
    {
        Validate(new DateOnly(2027, 1, 5)).ShouldBeEmpty();
        Validate(Today).ShouldBeEmpty();
    }

    [Fact]
    public void DateInPastIsError()
    {
        var issue = Validate(new DateOnly(2027, 1, 1)).ShouldHaveSingleItem();

        issue.Code.ShouldBe("PRES001");
        issue.Severity.ShouldBe(Severity.Error);
        issue.Arguments.ShouldBe(["01.01.2027"]);
    }

    [Theory]
    [InlineData(2027, 1, 6)]
    [InlineData(2027, 1, 9)]
    public void NonWorkingDayIsWarning(int year, int month, int day)
    {
        var issue = Validate(new DateOnly(year, month, day)).ShouldHaveSingleItem();

        issue.Code.ShouldBe("PRES002");
        issue.Severity.ShouldBe(Severity.Warning);
    }

    [Fact]
    public void MoreThanConfiguredWorkingDaysAheadIsWarning()
    {
        Validate(new DateOnly(2027, 1, 19)).ShouldBeEmpty();

        var issue = Validate(new DateOnly(2027, 1, 20)).ShouldHaveSingleItem();

        issue.Code.ShouldBe("PRES003");
        issue.Arguments.ShouldBe(["11", "10"]);
    }

    private static IReadOnlyList<ValidationIssue> Validate(DateOnly date) =>
        PresentationDateValidator.Validate(date, Today, new PresentationSettings(), PresentationDateCalculatorTests.Calendar());
}

using Shouldly;
using Xunit;
using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Tests.Common;

public sealed class ResultTests
{
    private static readonly OperationError SomeError = OperationError.Create(ErrorKind.NotFound, "Key", "a");

    [Fact]
    public void SuccessfulResultHasValue()
    {
        var result = Result.Ok(42);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(42);
        result.Error.ShouldBeNull();
    }

    [Fact]
    public void FailedResultHasErrorAndThrowsOnValue()
    {
        var result = Result.Fail<int>(SomeError);

        result.IsSuccess.ShouldBeFalse();
        result.Error.ShouldBe(SomeError);
        Should.Throw<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void NonGenericResultReportsSuccessAndFailure()
    {
        Result.Success.IsSuccess.ShouldBeTrue();
        Result failure = SomeError;
        failure.IsSuccess.ShouldBeFalse();
        failure.Error!.Arguments.ShouldBe(["a"]);
    }

    [Fact]
    public void IssueDefinitionCreatesIssueWithItsCodeAndSeverity()
    {
        var definition = new IssueDefinition("XYZ001", Severity.Warning, "Validation_Xyz");

        var issue = definition.For("field", "1") with { Suggestion = "2" };

        issue.Code.ShouldBe("XYZ001");
        issue.Severity.ShouldBe(Severity.Warning);
        issue.MessageKey.ShouldBe("Validation_Xyz");
        issue.Field.ShouldBe("field");
        issue.Arguments.ShouldBe(["1"]);
        issue.Suggestion.ShouldBe("2");
    }
}

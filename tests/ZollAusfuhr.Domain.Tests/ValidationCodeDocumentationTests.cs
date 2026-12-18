using Shouldly;
using Xunit;

namespace ZollAusfuhr.Domain.Tests;

/// <summary>Every issue code must be documented with its severity in docs/validation-codes.md.</summary>
public sealed class ValidationCodeDocumentationTests
{
    private static readonly string[] DocumentedRows =
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "docs", "validation-codes.md"));

    [Fact]
    public void EveryIssueCodeIsDocumentedWithItsSeverity()
    {
        foreach (var definition in IssueCatalog.Definitions())
        {
            DocumentedRows.ShouldContain(
                row => row.StartsWith($"| {definition.Code} | {definition.Severity} |", StringComparison.Ordinal),
                definition.Code);
        }
    }
}

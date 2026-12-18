using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Tenants;

/// <summary>Collects issues and filters placeholder values before format checks.</summary>
internal sealed class IssueCollector
{
    private const string PlaceholderMarker = "TODO";

    private readonly List<ValidationIssue> _issues = [];

    public IReadOnlyList<ValidationIssue> Issues => _issues;

    public void Add(ValidationIssue issue) => _issues.Add(issue);

    public void AddIf(bool condition, IssueDefinition definition, string field, params string[] arguments)
    {
        if (condition)
        {
            _issues.Add(definition.For(field, arguments));
        }
    }

    /// <summary>
    /// Reports a placeholder value (TEN002) and returns <see langword="false"/> so that the caller
    /// skips the format check of that field; one issue per field is enough.
    /// </summary>
    public bool IsReal(string? value, string field)
    {
        if (value is not null && value.Contains(PlaceholderMarker, StringComparison.Ordinal))
        {
            _issues.Add(TenantIssues.PlaceholderValue.For(field));
            return false;
        }

        return true;
    }
}
